using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>
    /// The one filter of the panel: category, sub-types and status. The header, the tab counts, the list,
    /// the markers and the rings all use it, so their numbers always agree.
    /// Sub-types apply only inside their category. "All" (no category, or no sub-type chosen) = no filter.
    /// </summary>
    public sealed class ViewFilter
    {
        private readonly HashSet<ServiceKind> kinds;

        public ViewFilter(Category? category, IEnumerable<ServiceKind> selectedKinds, BuildingFilter status)
        {
            Category = category;
            Status = status;

            // Keep only the sub-types of this category; all of them (or none) means no sub-type filter.
            IReadOnlyList<ServiceKind> offered = category.HasValue ? ServiceKinds.Of(category.Value) : new ServiceKind[0];
            HashSet<ServiceKind> chosen = new(selectedKinds ?? new ServiceKind[0]);
            chosen.IntersectWith(offered);
            kinds = chosen.Count == 0 || chosen.Count == offered.Count ? new HashSet<ServiceKind>() : chosen;
        }

        public Category? Category { get; }

        public BuildingFilter Status { get; }

        /// <summary>The sub-types that filter the view. Empty = all sub-types.</summary>
        public IReadOnlyCollection<ServiceKind> Kinds => kinds;

        public bool HasKindFilter => kinds.Count > 0;

        public bool PassesBuilding(BuildingReport b)
        {
            if (Category.HasValue && b.Category != Category.Value)
            {
                return false;
            }
            if (HasKindFilter && !kinds.Contains(b.Snapshot.Kind))
            {
                return false;
            }
            return BuildingOrder.Keep(b, Status);
        }

        public bool PassesCoverage(ServiceCoverage c)
        {
            if (Category.HasValue && c.Category != Category.Value)
            {
                return false;
            }
            return !HasKindFilter || kinds.Contains(ServiceKinds.KindOf(c.Service));
        }

        /// <summary>A problem group passes when its category matches and one of its buildings passes.</summary>
        public bool PassesGroup(ProblemGroup g)
        {
            if (Category.HasValue && g.Category != Category.Value)
            {
                return false;
            }
            return !HasKindFilter || g.Buildings.Any(PassesBuilding);
        }

        public IReadOnlyList<BuildingReport> Buildings(IEnumerable<BuildingReport> all)
        {
            return all.Where(PassesBuilding).ToList();
        }

        public IReadOnlyList<ServiceCoverage> Coverage(IEnumerable<ServiceCoverage> all)
        {
            return all.Where(PassesCoverage).ToList();
        }

        public IReadOnlyList<ProblemGroup> Problems(IEnumerable<ProblemGroup> all)
        {
            return all.Where(PassesGroup).ToList();
        }
    }
}
