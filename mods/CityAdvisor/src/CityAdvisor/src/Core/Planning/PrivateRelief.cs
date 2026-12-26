using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>
    /// 2.1.0: how many pupils a private school could take from a full public school. Pure logic. Only the homes that choose a private
    /// school count, and only when their school is one of the full ones (<c>fullLots</c>).
    /// </summary>
    public static class PrivateRelief
    {
        /// <summary>The distance in which the pupils of one home count as a group (metres, 2D).</summary>
        public const float ReachMeters = 1000f;

        /// <summary>Up to this many homes are tried as the centre of the group, the ones with the most pupils first.</summary>
        public const int MaxCentres = 400;

        /// <summary>
        /// The most pupils that one spot within <see cref="ReachMeters"/> can send to a private school. Each home is tried as the centre.
        /// Zero when there are no such homes.
        /// </summary>
        public static int PupilsWithinReach(IReadOnlyList<LotNeedSnapshot> lots, CoverageService service, ISet<int> fullLots)
        {
            if (lots == null || fullLots == null || fullLots.Count == 0)
            {
                return 0;
            }

            var homes = new List<(float X, float Z, double Pupils)>();
            foreach (LotNeedSnapshot lot in lots)
            {
                if (!lot.ChoosesPrivate)
                {
                    continue;
                }

                ServiceNeed need = lot.NeedFor(service);
                if (need != null && need.AssignedLot >= 0 && fullLots.Contains(need.AssignedLot) && need.Users > 0f)
                {
                    homes.Add((lot.X, lot.Z, need.Users));
                }
            }

            double best = 0.0;
            foreach ((float X, float Z, double Pupils) centre in homes.OrderByDescending(h => h.Pupils).Take(MaxCentres))
            {
                double sum = 0.0;
                foreach ((float X, float Z, double Pupils) home in homes)
                {
                    double dx = home.X - centre.X;
                    double dz = home.Z - centre.Z;
                    if (dx * dx + dz * dz <= ReachMeters * ReachMeters)
                    {
                        sum += home.Pupils;
                    }
                }
                best = Math.Max(best, sum);
            }
            return (int)Math.Round(best);
        }
    }
}
