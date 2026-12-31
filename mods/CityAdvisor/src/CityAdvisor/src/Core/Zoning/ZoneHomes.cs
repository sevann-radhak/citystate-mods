using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>2.6.0 (B2): builds the homes that <see cref="ZoneNeighbourhood"/> reads, from the data of the last scan. Pure: joins by lot index.</summary>
    public static class ZoneHomes
    {
        public static IReadOnlyList<ZoneHome> From(IReadOnlyList<HomeHealthInput> homes, IReadOnlyList<HomeWealthInput> wealth, IReadOnlyList<LotNeedSnapshot> needs)
        {
            var result = new List<ZoneHome>();
            if (homes == null)
            {
                return result;
            }
            var wealthByLot = new Dictionary<int, HomeWealthInput>();
            if (wealth != null)
            {
                foreach (HomeWealthInput w in wealth)
                {
                    wealthByLot.TryAdd(w.LotIndex, w);
                }
            }
            var needsByLot = new Dictionary<int, LotNeedSnapshot>();
            if (needs != null)
            {
                foreach (LotNeedSnapshot n in needs)
                {
                    needsByLot.TryAdd(n.LotIndex, n);
                }
            }

            foreach (HomeHealthInput h in homes)
            {
                var home = new ZoneHome
                {
                    At = new ZonePoint(h.X, h.Z),
                    Residents = Math.Max(0, h.Residents),
                };
                if (wealthByLot.TryGetValue(h.LotIndex, out HomeWealthInput w))
                {
                    home.CommuteSeconds = w.CommuteSeconds;
                    home.Unemployed = Math.Max(0, w.Workers - w.Employed);
                }
                if (needsByLot.TryGetValue(h.LotIndex, out LotNeedSnapshot need))
                {
                    ServiceNeed elementary = need.NeedFor(CoverageService.Elementary);
                    home.ElementaryUsers = elementary?.Users ?? 0f;
                    home.ElementaryUncovered = elementary != null && elementary.IsUncovered;
                    ServiceNeed hospital = need.NeedFor(CoverageService.Hospital);
                    home.HospitalUsers = hospital?.Users ?? 0f;
                    home.HospitalUncovered = hospital != null && hospital.IsUncovered;
                }
                result.Add(home);
            }
            return result;
        }
    }
}
