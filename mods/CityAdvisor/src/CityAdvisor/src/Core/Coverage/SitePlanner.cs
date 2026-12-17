using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Coverage
{
    /// <summary>The best place for one new building of a service, and what it would cover.</summary>
    public readonly struct SitePlan
    {
        public SitePlan(float x, float y, float z, int coveredLots, float coveredDemand, int totalGapLots,
            float totalGapDemand, float avgDistanceBefore, float avgDistanceAfter)
        {
            X = x;
            Y = y;
            Z = z;
            CoveredLots = coveredLots;
            CoveredDemand = coveredDemand;
            TotalGapLots = totalGapLots;
            TotalGapDemand = totalGapDemand;
            AvgDistanceBefore = avgDistanceBefore;
            AvgDistanceAfter = avgDistanceAfter;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        /// <summary>Gap lots within the free distance of the site.</summary>
        public int CoveredLots { get; }

        /// <summary>Demand of those lots (residents or jobs).</summary>
        public float CoveredDemand { get; }

        public int TotalGapLots { get; }
        public float TotalGapDemand { get; }

        /// <summary>Average distance from the gap lots to the nearest existing building, in metres.</summary>
        public float AvgDistanceBefore { get; }

        /// <summary>The same average after the new building is placed, in metres.</summary>
        public float AvgDistanceAfter { get; }

        /// <summary>Share of the gap demand the site covers, 0 to 1.</summary>
        public float CoveredShare => TotalGapDemand > 0f ? CoveredDemand / TotalGapDemand : 0f;
    }

    /// <summary>
    /// Greedy maximum coverage: the candidate site (a gap lot or the demand centre) that covers the most gap
    /// demand within the free distance. Deterministic. Pure logic, so the tests cover it.
    /// Why not the centroid: with two far-apart neighbourhoods the centroid falls between them and serves neither.
    /// </summary>
    public static class SitePlanner
    {
        /// <summary>Candidates are the gap lots with the highest demand, up to this count.</summary>
        public const int MaxCandidates = 300;

        /// <summary>Where the game's own rule forbids a second building of one kind (see <see cref="SuggestedSite"/>).</summary>
        public const float ExistingRadiusMeters = SuggestedSite.ExistingRadiusMeters;

        /// <summary>
        /// Plans one building for a service. Returns false when there are no gap lots or no admissible site.
        /// A lot beyond the free distance is not a gap: it still has the service (GAME-MECHANICS §2).
        /// </summary>
        /// <param name="lots">All lots of the city with their needs.</param>
        /// <param name="service">The service to plan.</param>
        /// <param name="existing">Positions (x, y, z) of the existing buildings of this service.</param>
        /// <param name="isGap">Which needs the site must serve. Null = only lots without any building.</param>
        public static bool TryPlan(IEnumerable<LotNeedSnapshot> lots, CoverageService service,
            IReadOnlyList<(float X, float Y, float Z)> existing, out SitePlan plan,
            Func<ServiceNeed, bool> isGap = null)
        {
            isGap ??= need => need.IsUncovered;
            plan = default;
            if (lots == null)
            {
                return false;
            }

            List<Gap> gaps = new();
            NeedIndex index = NeedIndex.Peek(lots);
            if (index != null)
            {
                for (int i = 0; i < index.Count(service); i++)
                {
                    ServiceNeed need = index.Need(service, i);
                    if (need.Users <= 0f || !isGap(need))
                    {
                        continue;
                    }
                    LotNeedSnapshot lot = index.Lot(service, i);
                    gaps.Add(new Gap(lot.X, lot.Y, lot.Z, need.Users));
                }
            }
            else
            {
                foreach (LotNeedSnapshot lot in lots)
                {
                    ServiceNeed need = lot.NeedFor(service);
                    if (need == null || need.Users <= 0f || !isGap(need))
                    {
                        continue;
                    }
                    gaps.Add(new Gap(lot.X, lot.Y, lot.Z, need.Users));
                }
            }
            if (gaps.Count == 0)
            {
                return false;
            }

            float totalDemand = 0f, cx = 0f, cy = 0f, cz = 0f;
            foreach (Gap g in gaps)
            {
                totalDemand += g.Demand;
                cx += g.X * g.Demand;
                cy += g.Y * g.Demand;
                cz += g.Z * g.Demand;
            }
            cx /= totalDemand;
            cy /= totalDemand;
            cz /= totalDemand;

            // Candidates: the highest-demand gap lots, then the demand centre (both admissible only when free).
            List<Gap> candidates = new(gaps);
            candidates.Sort((a, b) => b.Demand.CompareTo(a.Demand));
            if (candidates.Count > MaxCandidates)
            {
                candidates.RemoveRange(MaxCandidates, candidates.Count - MaxCandidates);
            }
            candidates.Add(new Gap(cx, cy, cz, 0f));

            // 1.2.1 E4: the gaps in a grid whose cell is the free distance, so a candidate looks at 3 x 3 cells, not at every gap.
            var gapX = new float[gaps.Count];
            var gapZ = new float[gaps.Count];
            for (int i = 0; i < gaps.Count; i++)
            {
                gapX[i] = gaps[i].X;
                gapZ[i] = gaps[i].Z;
            }
            var grid = new PointGrid(gapX, gapZ, CoverageThresholds.FreeDistanceMeters);
            float free2 = Sq(CoverageThresholds.FreeDistanceMeters);
            float bestScore = -1f;
            float bestTie = float.MaxValue;
            Gap best = default;
            bool found = false;
            foreach (Gap c in candidates)
            {
                if (NearAny(c.X, c.Z, existing))
                {
                    continue;
                }

                // The sum keeps the order of the gaps, so the score is the same number as with a full scan.
                float score = 0f;
                int near = grid.Collect(c.X, c.Z, sorted: true);
                for (int k = 0; k < near; k++)
                {
                    Gap g = gaps[grid.Found[k]];
                    if (Dist2(c.X, c.Z, g.X, g.Z) <= free2)
                    {
                        score += g.Demand;
                    }
                }

                float tie = Dist2(c.X, c.Z, cx, cz);
                if (!found || score > bestScore || (score == bestScore && tie < bestTie))
                {
                    found = true;
                    bestScore = score;
                    bestTie = tie;
                    best = c;
                }
            }
            if (!found)
            {
                return false;
            }

            // Covered lots and the distances before and after.
            int covered = 0;
            float coveredDemand = 0f;
            float before = 0f, after = 0f;
            int measured = 0;
            foreach (Gap g in gaps)
            {
                float toBest2 = Dist2(best.X, best.Z, g.X, g.Z);
                if (toBest2 <= free2)
                {
                    covered++;
                    coveredDemand += g.Demand;
                }

                float nearestBefore = Nearest(g.X, g.Z, existing);
                if (float.IsPositiveInfinity(nearestBefore))
                {
                    continue;   // No building of this service anywhere: no distance to compare.
                }
                float nearestAfter = Math.Min(nearestBefore, (float)Math.Sqrt(toBest2));
                before += nearestBefore;
                after += nearestAfter;
                measured++;
            }

            float avgBefore = measured > 0 ? before / measured : 0f;
            float avgAfter = measured > 0 ? after / measured : 0f;
            plan = new SitePlan(best.X, best.Y, best.Z, covered, coveredDemand, gaps.Count, totalDemand, avgBefore, avgAfter);
            return true;
        }

        private static bool NearAny(float x, float z, IReadOnlyList<(float X, float Y, float Z)> existing)
        {
            if (existing == null)
            {
                return false;
            }
            float radius2 = Sq(ExistingRadiusMeters);
            for (int i = 0; i < existing.Count; i++)
            {
                if (Dist2(x, z, existing[i].X, existing[i].Z) <= radius2)
                {
                    return true;
                }
            }
            return false;
        }

        private static float Nearest(float x, float z, IReadOnlyList<(float X, float Y, float Z)> existing)
        {
            if (existing == null || existing.Count == 0)
            {
                return float.PositiveInfinity;
            }

            // The square root is monotonic, so the nearest square is the nearest distance: one root, not one per building.
            float best2 = float.PositiveInfinity;
            for (int i = 0; i < existing.Count; i++)
            {
                float d2 = Dist2(x, z, existing[i].X, existing[i].Z);
                if (d2 < best2)
                {
                    best2 = d2;
                }
            }
            return float.IsPositiveInfinity(best2) ? best2 : (float)Math.Sqrt(best2);
        }

        private static float Dist2(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return dx * dx + dz * dz;
        }

        private static float Sq(float v) => v * v;

        private readonly struct Gap
        {
            public Gap(float x, float y, float z, float demand)
            {
                X = x;
                Y = y;
                Z = z;
                Demand = demand;
            }

            public float X { get; }
            public float Y { get; }
            public float Z { get; }
            public float Demand { get; }
        }
    }
}
