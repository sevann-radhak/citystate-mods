using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Nature
{
    /// <summary>
    /// Where a park is missing (2.6.0 A6): the spot that reaches the most residents who have little nature and no park within 250 m.
    /// Pure. It does not use SitePlanner: its distance is 400 m.
    /// </summary>
    public sealed class ParkGap
    {
        /// <summary>A home with no park within this distance (mod).</summary>
        public const double ReachMeters = 250;

        /// <summary>Homes with less nature than this are looked at (mod).</summary>
        public const float LowNature = 50f;

        /// <summary>Fewer residents than this near the spot: no gap is shown (mod).</summary>
        public const int MinResidents = 200;

        /// <summary>The homes with the most residents that are candidates, besides the centre of all (mod).</summary>
        public const int CandidateHomes = 50;

        public int Residents;
        public float X;
        public float Y;
        public float Z;

        public static ParkGap Of(IReadOnlyList<HomeHealthInput> homes, IReadOnlyList<ParkFacts> parks)
        {
            return Of(homes, parks, null);
        }

        /// <summary>
        /// B11: the same search, and the park buildings count too. A built park building is a point: a home is within reach of it
        /// when its distance to that point is 250 m or less (the building's size is not in the scan). Round 3 (PC2): a spot 41 m from a park building was proposed.
        /// </summary>
        public static ParkGap Of(IReadOnlyList<HomeHealthInput> homes, IReadOnlyList<ParkFacts> parks, IReadOnlyList<ParkSnapshot> buildings)
        {
            if (homes == null || homes.Count == 0)
            {
                return null;
            }
            IReadOnlyList<ParkFacts> all = parks ?? Array.Empty<ParkFacts>();
            IReadOnlyList<ParkSnapshot> built = (buildings ?? Array.Empty<ParkSnapshot>()).Where(b => b.IsBuilt).ToList();

            var lacking = new List<HomeHealthInput>();
            foreach (HomeHealthInput h in homes)
            {
                if (h.ParksNature >= LowNature || h.Residents <= 0)
                {
                    continue;
                }
                if (Math.Min(NearestParkEdge(h, all), NearestBuilding(h, built)) > ReachMeters)
                {
                    lacking.Add(h);
                }
            }
            if (lacking.Count == 0)
            {
                return null;
            }

            double cx = lacking.Average(h => (double)h.X), cz = lacking.Average(h => (double)h.Z);
            var candidates = lacking
                .OrderByDescending(h => h.Residents)
                .Take(CandidateHomes)
                .Select(h => (X: (double)h.X, Z: (double)h.Z))
                .ToList();
            candidates.Add((cx, cz));

            long bestSum = -1;
            double bestToCentre = double.MaxValue, bestX = 0, bestZ = 0;
            foreach (var c in candidates)
            {
                long sum = 0;
                foreach (HomeHealthInput h in lacking)
                {
                    if (Dist(c.X, c.Z, h.X, h.Z) <= ReachMeters)
                    {
                        sum += h.Residents;
                    }
                }
                double toCentre = Dist(c.X, c.Z, cx, cz);
                if (sum > bestSum || (sum == bestSum && toCentre < bestToCentre))
                {
                    bestSum = sum;
                    bestToCentre = toCentre;
                    bestX = c.X;
                    bestZ = c.Z;
                }
            }
            if (bestSum < MinResidents)
            {
                return null;
            }

            HomeHealthInput nearest = lacking.OrderBy(h => Dist(bestX, bestZ, h.X, h.Z)).First();
            return new ParkGap
            {
                Residents = (int)Math.Min(int.MaxValue, bestSum),
                X = (float)bestX,
                Y = nearest.Y,
                Z = (float)bestZ,
            };
        }

        /// <summary>Distance from a home to the nearest park edge: to the centre, less the radius of the park, not below 0.</summary>
        private static double NearestParkEdge(HomeHealthInput h, IReadOnlyList<ParkFacts> parks)
        {
            double best = double.MaxValue;
            foreach (ParkFacts p in parks)
            {
                double radius = Math.Sqrt(p.Cells * ParkRules.CellM2 / Math.PI);
                double edge = Math.Max(0, Dist(h.X, h.Z, p.X, p.Z) - radius);
                if (edge < best)
                {
                    best = edge;
                }
            }
            return best;
        }

        /// <summary>
        /// Distance from a home to the nearest built park building: to its centre, less its radius (B13), not below 0.
        /// Without a radius it is the distance to the centre. Infinite when there is none.
        /// </summary>
        private static double NearestBuilding(HomeHealthInput h, IReadOnlyList<ParkSnapshot> buildings)
        {
            double best = double.MaxValue;
            foreach (ParkSnapshot b in buildings)
            {
                double d = Math.Max(0, Dist(h.X, h.Z, b.X, b.Z) - b.Radius);
                if (d < best)
                {
                    best = d;
                }
            }
            return best;
        }

        private static double Dist(double ax, double az, double bx, double bz)
        {
            double dx = ax - bx, dz = az - bz;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
