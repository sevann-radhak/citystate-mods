using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// 2.7.0 I2: which private schools get a map icon. Pure logic, so the tests cover it. The icons are not buildings: they
    /// do not count in the problems, the red number, the network or the warnings.
    /// </summary>
    public static class PrivateMarkers
    {
        /// <summary>The most icons on the map at once.</summary>
        public const int Max = 200;

        /// <summary>
        /// The schools that show an icon under the panel's filter. Only with the filter "All" of the status, and only when the
        /// category is "All" or Education. With a sub-type, only the schools of that sub-type. Built first, most pupils first, then the
        /// schools that are not built. At most <see cref="Max"/>.
        /// </summary>
        public static IReadOnlyList<PrivateSchool> Visible(IReadOnlyList<PrivateSchool> schools, ViewFilter view)
        {
            if (schools == null || schools.Count == 0 || view == null)
            {
                return new PrivateSchool[0];
            }
            if (view.Status != BuildingFilter.All)
            {
                return new PrivateSchool[0];
            }
            if (view.Categories.Count > 0 && !view.Categories.Contains(Category.Education))
            {
                return new PrivateSchool[0];
            }

            IEnumerable<PrivateSchool> chosen = schools;
            if (view.HasKindFilter)
            {
                chosen = chosen.Where(s => view.Kinds.Contains(s.Kind));
            }
            return chosen
                .OrderBy(s => s.Built ? 0 : 1)   // rev 1: the built ones first, by pupils; then the ones not built
                .ThenByDescending(s => s.Pupils)
                .Take(Max)
                .ToList();
        }
    }
}
