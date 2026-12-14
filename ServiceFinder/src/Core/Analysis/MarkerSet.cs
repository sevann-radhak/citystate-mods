using System;
using ServiceFinder.src.Core.Domain;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>
    /// What the map markers show. Always every building: the panel's filters (category, sub-types, status, sort)
    /// only change the list. F6 therefore shows or hides all markers, whatever the panel shows.
    /// </summary>
    public static class MarkerSet
    {
        /// <summary>A view with no restriction: it passes every building.</summary>
        public static ViewFilter Unfiltered => new ViewFilter(null, Array.Empty<ServiceKind>(), BuildingFilter.All);
    }
}
