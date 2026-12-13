using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>Finds the lots without service, or with it too far away. Pure logic, no game types.</summary>
    public static class CoverageAnalyzer
    {
        /// <summary>
        /// Groups the needs by service, gap and kind of lot. Needs with no demand are ignored, and Fire
        /// is ignored when the city has no fire station. Order: uncovered first, then service order,
        /// then homes before businesses.
        /// </summary>
        public static IReadOnlyList<ServiceCoverage> Analyze(IEnumerable<LotNeedSnapshot> lots, bool hasFireBuildings)
        {
            var groups = new Dictionary<(CoverageService Service, CoverageGap Gap, bool IsResidential), List<LotNeedSnapshot>>();
            if (lots != null)
            {
                foreach (LotNeedSnapshot lot in lots)
                {
                    foreach (ServiceNeed need in lot.Needs)
                    {
                        if (need.Users <= 0f || (need.Service == CoverageService.Fire && !hasFireBuildings))
                        {
                            continue;
                        }

                        CoverageGap gap;
                        if (need.IsUncovered)
                        {
                            gap = CoverageGap.Uncovered;
                        }
                        else if (need.IsFar)
                        {
                            gap = CoverageGap.Far;
                        }
                        else
                        {
                            continue;
                        }

                        var key = (need.Service, gap, lot.IsResidential);
                        if (!groups.TryGetValue(key, out List<LotNeedSnapshot> members))
                        {
                            members = new List<LotNeedSnapshot>();
                            groups[key] = members;
                        }
                        members.Add(lot);
                    }
                }
            }

            return groups
                .OrderBy(g => g.Key.Gap)
                .ThenBy(g => g.Key.Service)
                .ThenByDescending(g => g.Key.IsResidential)
                .Select(g => new ServiceCoverage(g.Key.Service, g.Key.Gap, g.Key.IsResidential, g.Value))
                .ToList();
        }
    }
}
