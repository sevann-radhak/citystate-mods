using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// What the map markers show. With the panel on screen: the panel's filter. Without it: every building,
    /// or the panel's filter when the player keeps it for F6.
    /// </summary>
    public static class MarkerSet
    {
        /// <summary>A view with no restriction: it passes every building.</summary>
        public static ViewFilter Unfiltered => new ViewFilter(null, Array.Empty<ServiceKind>(), BuildingFilter.All);

        /// <summary>The categories saved with the settings. Empty when none is kept. Numbers that are not valid are left out.</summary>
        public static IReadOnlyList<Category> KeptCategories(bool kept, IEnumerable<int> saved)
        {
            return !kept || saved == null
                ? Array.Empty<Category>()
                : saved.Where(c => Enum.IsDefined(typeof(Category), c)).Select(c => (Category)c).Distinct().ToArray();
        }

        /// <param name="panelView">The panel's present filter.</param>
        /// <param name="panelVisible">True while the panel is open and on screen.</param>
        /// <param name="kept">True when the player keeps the filter for F6.</param>
        public static ViewFilter For(ViewFilter panelView, bool panelVisible, bool kept)
        {
            return panelVisible || kept ? panelView : Unfiltered;
        }
    }
}
