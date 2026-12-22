using CityAdvisor.src.Core.Coverage;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>Knows when a plan was carried out: a building of its service appeared near the pin. Pure logic.</summary>
    public static class PlanTracker
    {
        /// <summary>
        /// True when a lot of the service that is not in <paramref name="before"/> (the lots when the tool was opened) is
        /// within <paramref name="radius"/> metres (2D, ground plane) of the pin.
        /// </summary>
        public static bool BuiltNear(IEnumerable<(int Lot, CoverageService Service, float X, float Z)> now, ISet<int> before,
            CoverageService service, float x, float z, float radius)
        {
            return BuiltAt(now, before, service, x, z, radius).HasValue;
        }

        /// <summary>1.6.0 §3.2: where that new building is (the first one found), or null. Its follow-up needs its position, not the pin's.</summary>
        public static (float X, float Z)? BuiltAt(IEnumerable<(int Lot, CoverageService Service, float X, float Z)> now, ISet<int> before,
            CoverageService service, float x, float z, float radius)
        {
            foreach ((int lot, CoverageService s, float lx, float lz) in now)
            {
                if (s != service || before.Contains(lot))
                {
                    continue;
                }

                float dx = lx - x;
                float dz = lz - z;
                if ((dx * dx) + (dz * dz) <= radius * radius)
                {
                    return (lx, lz);
                }
            }
            return null;
        }
    }
}
