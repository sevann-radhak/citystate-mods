using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>What the bottom box of the panel shows.</summary>
    public enum SelectionKind
    {
        None,
        Problem,
        Building,
    }

    /// <summary>
    /// The selection of the panel (SPEC v8.5, 2): the bottom box shows only the current choice. A new category filter
    /// clears it; a click on a problem card selects that problem; a click on a building selects that building. A
    /// building of a category the filter does not show is never kept. Vehicles are not part of it: they open their own
    /// card. Pure logic.
    /// </summary>
    public sealed class PanelSelection
    {
        public SelectionKind Kind { get; private set; }

        /// <summary>Lot of the selected building; -1 when no building is selected.</summary>
        public int Lot { get; private set; } = -1;

        /// <summary>Id of the selected problem card; null when no problem is selected.</summary>
        public string ProblemId { get; private set; }

        public bool IsEmpty => Kind == SelectionKind.None;

        public void Clear()
        {
            Kind = SelectionKind.None;
            Lot = -1;
            ProblemId = null;
        }

        /// <summary>A click on a building (list, map or "Go"). A lot below 0 clears the selection.</summary>
        public void ChooseBuilding(int lot)
        {
            if (lot < 0)
            {
                Clear();
                return;
            }

            Kind = SelectionKind.Building;
            Lot = lot;
            ProblemId = null;
        }

        /// <summary>A click on a problem card. An empty id clears the selection.</summary>
        public void ChooseProblem(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                Clear();
                return;
            }

            Kind = SelectionKind.Problem;
            ProblemId = id;
            Lot = -1;
        }

        /// <summary>The category filter changed: nothing stays selected.</summary>
        public void FilterChanged()
        {
            Clear();
        }

        /// <summary>
        /// After a scan or a filter change: drops a building that is gone or whose category the filter hides, and a
        /// problem that is no longer on the list. <paramref name="categoryOfLot"/> is null for a lot that is gone.
        /// Returns true when the selection was cleared.
        /// </summary>
        public bool Validate(IReadOnlyCollection<Category> filter, Func<int, Category?> categoryOfLot, IEnumerable<string> problemIds)
        {
            if (Kind == SelectionKind.Building)
            {
                Category? category = categoryOfLot?.Invoke(Lot);
                bool hidden = !category.HasValue || (filter != null && filter.Count > 0 && !filter.Contains(category.Value));
                if (hidden)
                {
                    Clear();
                    return true;
                }
            }
            else if (Kind == SelectionKind.Problem)
            {
                if (problemIds == null || !problemIds.Contains(ProblemId))
                {
                    Clear();
                    return true;
                }
            }
            return false;
        }
    }
}
