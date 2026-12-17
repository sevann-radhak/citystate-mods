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
        public float UsersMoved => Moves.Sum(m => m.UsersMoved);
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

        /// <summary>The open buildings of the service that are full (usage 100 % or more) and cannot expand.</summary>
        public static IReadOnlyList<BuildingReport> FullAtMax(CapacityBalance balance)
        {
            return balance.Open
                .Where(b => b.Snapshot.Capacity > 0f && b.Snapshot.Users >= b.Snapshot.Capacity && !b.Snapshot.CanExpand)
                .ToList();
        }

        /// <summary>Null when there is no full building at its maximum, no site, or no size that is safe.</summary>
        public static ReliefPlan Plan(CapacityBalance balance, IReadOnlyList<BuildingReport> full,
            IReadOnlyList<LotNeedSnapshot> lots, ServiceNumbers numbers, float totalServiceCost, int maxBlocks)
        {
            if (balance == null || full == null || full.Count == 0 || numbers == null || numbers.BlockCapacity <= 0f)
            {
                return null;
            }

            float excess = full.Sum(b => Math.Max(0f, b.Snapshot.Users - b.Snapshot.Capacity));
            ISet<int> fullLots = new HashSet<int>(full.Select(b => b.Snapshot.LotIndex));
            List<(float X, float Y, float Z)> existing = balance.Open.Concat(balance.Idle).Distinct()
                .Select(b => (b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z))
                .ToList();
            if (!SitePlanner.TryPlan(lots, balance.Service, existing, out SitePlan site, n => ServicePlanner.NeedsPlaces(n, fullLots)))
            {
                return null;
            }

            int first = Math.Max(1, BuildingAdvisor.BlocksFor(excess, numbers));
            for (int blocks = first; blocks <= Math.Max(first, maxBlocks); blocks++)
            {
                ForecastOutcome o = AssignmentForecast.RunDetailed(balance.Service, lots, balance.Open, site.X, site.Z,
                    blocks * numbers.BlockCapacity, numbers.BlockCapacity);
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
