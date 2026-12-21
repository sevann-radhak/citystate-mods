using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>What a relief building takes from one full building.</summary>
    public sealed record ReliefMove(BuildingReport From, float UsersMoved, float UsageBefore, float UsageAfter);

    /// <summary>A new building that relieves the full buildings that cannot grow any more.</summary>
    public sealed record ReliefPlan(SitePlan Site, int Blocks, float Places, BuildingAdvice Building,
        IReadOnlyList<ReliefMove> Moves, float NewUsers)
    {
        /// <summary>Usage of the new building after the lots move, 0 to 1 or more.</summary>
        public float NewUsage => Places > 0f ? NewUsers / Places : 0f;

        /// <summary>Users that leave the full buildings, summed.</summary>
        public float UsersMoved
        {
            get
            {
                double sum = 0.0;
                for (int i = 0; i < Moves.Count; i++)
                {
                    sum += Moves[i].UsersMoved;
                }
                return (float)sum;
            }
        }
    }

    /// <summary>
    /// A full building at its maximum size cannot be expanded: the way out is another building near the homes that
    /// use it. The game gives each home the building with the lowest score (distance beyond 400 m plus use), so the
    /// new building must stand near those homes. The size is the smallest that leaves every full building below
    /// <see cref="TargetUsage"/> and raises no game alert (<see cref="AssignmentForecast"/>). Pure logic.
    /// </summary>
    public static class ReliefPlanner
    {
        public const float TargetUsage = 0.95f;

        /// <summary>
        /// The open buildings of the service that cannot expand and have reached <paramref name="minUsage"/> of their
        /// capacity: full (1, the default) or nearly full (Thresholds.NearlyFull, 1.5.0 P5).
        /// </summary>
        public static IReadOnlyList<BuildingReport> FullAtMax(CapacityBalance balance, float minUsage = 1f)
        {
            List<BuildingReport> result = new();
            foreach (BuildingReport b in balance.Open)
            {
                if (b.Snapshot.Capacity > 0f && b.Snapshot.Users >= b.Snapshot.Capacity * minUsage && !b.Snapshot.CanExpand)

                {
                    result.Add(b);
                }
            }
            return result;
        }

        /// <summary>Null when there is no full building at its maximum, no site, or no size that is safe.</summary>
        public static ReliefPlan Plan(CapacityBalance balance, IReadOnlyList<BuildingReport> full,
            IReadOnlyList<LotNeedSnapshot> lots, ServiceNumbers numbers, float totalServiceCost, int maxBlocks)
        {
            if (balance == null || full == null || full.Count == 0 || numbers == null || numbers.BlockCapacity <= 0f)
            {
                return null;
            }

            double excessSum = 0.0;
            ISet<int> fullLots = new HashSet<int>();
            foreach (BuildingReport b in full)
            {
                excessSum += Math.Max(0f, b.Snapshot.Users - b.Snapshot.Capacity);
                fullLots.Add(b.Snapshot.LotIndex);
            }
            float excess = (float)excessSum;
            List<(float X, float Y, float Z)> existing = ServicePlanner.ExistingPlaces(balance);
            if (!SitePlanner.TryPlan(lots, balance.Service, existing, out SitePlan site, n => ServicePlanner.NeedsPlaces(n, fullLots)))
            {
                return null;
            }

            // Use what exists first (1.3.0): a building of the service that is off or not finished near the site takes the users first.
            float r2 = ServicePlanner.ReplaceRadius * ServicePlanner.ReplaceRadius;
            if (balance.Idle != null && balance.Idle.Any(b => ((b.Snapshot.X - site.X) * (b.Snapshot.X - site.X)) + ((b.Snapshot.Z - site.Z) * (b.Snapshot.Z - site.Z)) <= r2))
            {
                return null;
            }

            int first = Math.Max(1, BuildingAdvisor.BlocksFor(excess, numbers));
            using ForecastContext context = AssignmentForecast.Prepare(balance.Service, lots, balance.Open, site.X, site.Z);   // once: the lots and their costs do not depend on the size
            for (int blocks = first; blocks <= Math.Max(first, maxBlocks); blocks++)
            {
                ForecastOutcome o = AssignmentForecast.RunDetailed(context, blocks * numbers.BlockCapacity, numbers.BlockCapacity);
                if (o.Result != ForecastResult.Safe)
                {
                    continue;
                }

                List<ReliefMove> moves = new();
                bool relieved = true;
                foreach (BuildingReport b in full)
                {
                    int i = IndexOf(balance.Open, b);
                    if (i < 0 || o.Capacity[i] <= 0f)
                    {
                        relieved = false;
                        break;
                    }

                    relieved &= o.UsersAfter[i] / o.Capacity[i] < TargetUsage;
                    moves.Add(new ReliefMove(b, o.UsersBefore[i] - o.UsersAfter[i], o.UsersBefore[i] / o.Capacity[i], o.UsersAfter[i] / o.Capacity[i]));
                }
                if (!relieved)
                {
                    continue;
                }

                float newUsers = o.UsersAfter[o.UsersAfter.Length - 1];
                float places = blocks * numbers.BlockCapacity;
                return new ReliefPlan(site, blocks, places, BuildingAdvisor.Plan(Math.Max(newUsers, 1f), blocks, numbers, totalServiceCost),
                    moves, newUsers);
            }
            return null;
        }

        private static int IndexOf(IReadOnlyList<BuildingReport> list, BuildingReport b)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], b))
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
