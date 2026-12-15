using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// The one filter of the panel: categories, sub-types and status. The header, the tab counts, the list,
    /// the markers and the rings all use it, so their numbers always agree.
    /// Sub-types apply only while one category is chosen. "All" (no category, or no sub-type chosen) = no filter.
    /// </summary>
    public sealed class ViewFilter
    {
        private readonly HashSet<Category> categories;
        private readonly HashSet<ServiceKind> kinds;

        /// <param name="selected">Chosen categories. Null or empty = all.</param>
        /// <param name="selectedKinds">Chosen sub-types. Null or empty = all.</param>
        /// <param name="status">Status filter of the buildings.</param>
        public ViewFilter(IEnumerable<Category> selected, IEnumerable<ServiceKind> selectedKinds, BuildingFilter status)
        {
            categories = new HashSet<Category>(selected ?? new Category[0]);
            Status = status;

            // Keep only the sub-types of this category; all of them (or none) means no sub-type filter.
            IReadOnlyList<ServiceKind> offered = categories.Count == 1 ? ServiceKinds.Of(categories.First()) : new ServiceKind[0];
            HashSet<ServiceKind> chosen = new(selectedKinds ?? new ServiceKind[0]);
            chosen.IntersectWith(offered);
            kinds = chosen.Count == 0 || chosen.Count == offered.Count ? new HashSet<ServiceKind>() : chosen;
        }

        /// <summary>The chosen categories. Empty = all.</summary>
        public IReadOnlyCollection<Category> Categories => categories;

        public BuildingFilter Status { get; }

        /// <summary>The sub-types that filter the view. Empty = all sub-types.</summary>
        public IReadOnlyCollection<ServiceKind> Kinds => kinds;

        public bool HasKindFilter => kinds.Count > 0;

        private bool PassesCategory(Category category)
        {
            return categories.Count == 0 || categories.Contains(category);
        }

        public bool PassesBuilding(BuildingReport b)
        {
            if (!PassesCategory(b.Category))
            {
                return false;
            }
            if (HasKindFilter && !kinds.Contains(b.Snapshot.Kind))
            {
                return false;
            }
            return BuildingOrder.Keep(b, Status);
        }

        /// <summary>A building-problem card passes as its group; any other card by its category and service.</summary>
        public bool PassesAdvice(Advice a)
        {
            if (a.Group != null)
            {
                return PassesGroup(a.Group);
            }
            if (a.AnyCategory)
            {
                return categories.Count == 0 && !HasKindFilter;
            }
            if (!PassesCategory(a.Category))
            {
                return false;
            }
            return !HasKindFilter || kinds.Contains(ServiceKinds.KindOf(a.Service));
        }

        /// <summary>A problem group passes when its category matches and one of its buildings passes.</summary>
        public bool PassesGroup(ProblemGroup g)
        {
            if (!PassesCategory(g.Category))
            {
                return false;
            }
            return !HasKindFilter || g.Buildings.Any(PassesBuilding);
        }

        public IReadOnlyList<BuildingReport> Buildings(IEnumerable<BuildingReport> all)
        {
            return all.Where(PassesBuilding).ToList();
        }

        /// <summary>The cards that pass, in panel order: most severe first, then the highest impact, then the most homes (see ImpactRules).</summary>
        public IReadOnlyList<Advice> Cards(IEnumerable<Advice> all)
        {
            return all.Where(PassesAdvice)
                .OrderByDescending(a => a.Severity)
                .ThenByDescending(a => a.Impact)
                .ThenByDescending(a => a.Homes)
                .ThenBy(a => a.Group != null)
                .ToList();
        }

        public IReadOnlyList<ProblemGroup> Problems(IEnumerable<ProblemGroup> all)
        {
            return all.Where(PassesGroup).ToList();
        }
    }
}
