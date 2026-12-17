using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Buffers;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>What the game would show after a new building opens.</summary>
    public enum ForecastResult
    {
        Safe,

        /// <summary>A building would get the Expenses alert.</summary>
        Oversized,

        /// <summary>A building would get the OverloadWarning alert.</summary>
        Overloaded,
    }

    /// <summary>
    /// The detailed result of a forecast. The arrays have one entry per open building (same order as the list given) and
    /// the new building last.
    /// </summary>
    public sealed record ForecastOutcome(ForecastResult Result, float[] UsersBefore, float[] UsersAfter, float[] Capacity);

    /// <summary>
    /// What a forecast needs that does not depend on the size of the new building: the lots with demand, their present
    /// building and the cost of each building for each lot (flat arrays). Built once per site by
    /// <see cref="AssignmentForecast.Prepare"/>, read-only afterwards: every size of the new building starts from it.
    /// </summary>
    public sealed class ForecastContext : IDisposable
    {
        private float[] cost;

        internal ForecastContext(CoverageService service, int count, float[] capacity, float[] expected, float[] demand,
            int[] assigned, float[] cost, float[] users)
        {
            Service = service;
            Count = count;
            Capacity = capacity;
            Expected = expected;
            Demand = demand;
            Assigned = assigned;
            this.cost = cost;
            Users = users;
        }

        /// <summary>Gives the cost table back to the pool. The context cannot be run afterwards. Calling it twice is harmless.</summary>
        public void Dispose()
        {
            float[] rented = cost;
            cost = null;
            if (rented != null)
            {
                ArrayPool<float>.Shared.Return(rented);
            }
        }

        public CoverageService Service { get; }

        /// <summary>Open buildings plus the new one.</summary>
        public int Count { get; }

        internal float[] Capacity { get; }
        internal float[] Expected { get; }
        internal float[] Demand { get; }
        internal int[] Assigned { get; }

        /// <summary>Lots × buildings, row by lot.</summary>
        internal float[] Cost => cost ?? throw new ObjectDisposedException(nameof(ForecastContext));

        /// <summary>Users of each building before the passes.</summary>
        internal float[] Users { get; }
    }

    /// <summary>
    /// Repeats the game's own assignment of lots to buildings (GAME-MECHANICS §2) with one more building,
    /// then checks every building against the game's alerts (§6). Pure logic.
    /// </summary>
    public static class AssignmentForecast
    {
        public const int Passes = 10;

        /// <param name="service">The service of the new building.</param>
        /// <param name="lots">All lots with their needs and their present building.</param>
        /// <param name="open">The open buildings of the service.</param>
        /// <param name="siteX">Place of the new building.</param>
        /// <param name="siteZ">Place of the new building.</param>
        /// <param name="newCapacity">Capacity of the new building with every job filled.</param>
        /// <param name="blockCapacity">Capacity of one block of the service.</param>
        public static ForecastResult Run(CoverageService service, IReadOnlyList<LotNeedSnapshot> lots,
            IReadOnlyList<BuildingReport> open, float siteX, float siteZ, float newCapacity, float blockCapacity)
        {
            using ForecastContext context = Prepare(service, lots, open, siteX, siteZ);
            return RunDetailed(context, newCapacity, blockCapacity).Result;
        }

        /// <summary>The same forecast, with the users of every building before and after the passes (same parameters as <see cref="Run"/>).</summary>
        public static ForecastOutcome RunDetailed(CoverageService service, IReadOnlyList<LotNeedSnapshot> lots,
            IReadOnlyList<BuildingReport> open, float siteX, float siteZ, float newCapacity, float blockCapacity)
        {
            using ForecastContext context = Prepare(service, lots, open, siteX, siteZ);
            return RunDetailed(context, newCapacity, blockCapacity);
        }

        /// <summary>The part of a forecast that does not depend on the size of the new building: one per site, then one run per size.</summary>
        public static ForecastContext Prepare(CoverageService service, IReadOnlyList<LotNeedSnapshot> lots,
            IReadOnlyList<BuildingReport> open, float siteX, float siteZ)
        {
            int count = open.Count + 1;
            var x = new float[count];
            var z = new float[count];
            var capacity = new float[count];
            var expected = new float[count];
            var users = new float[count];
            var indexOfLot = new Dictionary<int, int>(open.Count);
            for (int b = 0; b < open.Count; b++)
            {
                BuildingSnapshot s = open[b].Snapshot;
                x[b] = s.X;
                z[b] = s.Z;
                capacity[b] = s.Capacity;
                expected[b] = s.ExpectedCapacity;
                indexOfLot[s.LotIndex] = b;
            }
            x[count - 1] = siteX;
            z[count - 1] = siteZ;

            NeedIndex index = NeedIndex.Of(lots);
            int n = index.Count(service);
            var demand = new float[n];
            var assigned = new int[n];
            float[] cost = ArrayPool<float>.Shared.Rent(Math.Max(1, n * count));   // Returned by ForecastContext.Dispose; every cell used is written below
            int used = 0;
            for (int i = 0; i < n; i++)
            {
                ServiceNeed need = index.Need(service, i);
                if (need.Users <= 0f)
                {
                    continue;
                }

                LotNeedSnapshot lot = index.Lot(service, i);
                int current = indexOfLot.TryGetValue(need.AssignedLot, out int found) ? found : -1;
                if (current >= 0)
                {
                    users[current] += need.Users;
                }

                int row = used * count;
                for (int b = 0; b < count; b++)
                {
                    cost[row + b] = DistanceCost(lot.X - x[b], lot.Z - z[b]);
                }
                demand[used] = need.Users;
                assigned[used] = current;
                used++;
            }

            if (used < n)
            {
                Array.Resize(ref demand, used);
                Array.Resize(ref assigned, used);
            }
            return new ForecastContext(service, count, capacity, expected, demand, assigned, cost, users);
        }

        /// <summary>One run of the passes for one size of the new building. The context is not changed.</summary>
        public static ForecastOutcome RunDetailed(ForecastContext ctx, float newCapacity, float blockCapacity)
        {
            int count = ctx.Count;
            var capacity = (float[])ctx.Capacity.Clone();
            var expected = (float[])ctx.Expected.Clone();
            capacity[count - 1] = newCapacity;
            expected[count - 1] = newCapacity;
            var users = (float[])ctx.Users.Clone();
            var assigned = (int[])ctx.Assigned.Clone();
            float[] demand = ctx.Demand;
            float[] cost = ctx.Cost;

            float[] before = (float[])users.Clone();
            for (int pass = 0; pass < Passes; pass++)
            {
                bool moved = false;
                for (int i = 0; i < demand.Length; i++)
                {
                    int next = Choose(assigned[i], demand[i], cost, i * count, users, capacity);
                    if (next == assigned[i])
                    {
                        continue;
                    }
                    if (assigned[i] >= 0)
                    {
                        users[assigned[i]] -= demand[i];
                    }
                    users[next] += demand[i];
                    assigned[i] = next;
                    moved = true;
                }

                if (!moved)
                {
                    break;   // Nothing changed: the next passes would repeat this one
                }
            }

            // Only the alerts that the new building creates count. A building that was already Oversized or overloaded
            // before keeps its alert whatever we build, and the game needs subscribers for Expenses (MainInterface.cs:430):
            // a building left with no users has none. The new building is always tested (0 users = Oversized).
            bool oversized = false;
            for (int b = 0; b < count; b++)
            {
                bool isNew = b == count - 1;
                bool overBefore = !isNew && GameRules.IsOverloaded(before[b], capacity[b]);
                if (!overBefore && GameRules.IsOverloaded(users[b], capacity[b]))
                {
                    return new ForecastOutcome(ForecastResult.Overloaded, before, users, capacity);
                }

                bool oversizedBefore = !isNew && GameRules.IsOversized(before[b], blockCapacity, expected[b]);
                if (!oversizedBefore && (isNew || users[b] > 0f) && GameRules.IsOversized(users[b], blockCapacity, expected[b]))
                {
                    oversized = true;
                }
            }
            return new ForecastOutcome(oversized ? ForecastResult.Oversized : ForecastResult.Safe, before, users, capacity);
        }

        /// <summary>
        /// The building a lot uses next: the lowest score, with the game's 15 % hysteresis. The lot only moves when the best
        /// score is below <see cref="GameRules.SwitchBelow"/> of its present score, so no building at or above that limit can be
        /// the answer: the limit is where the search starts, and a building whose distance part alone reaches it is skipped
        /// without computing its load (the load part is never negative). The answer is the same as scanning every building.
        /// </summary>
        private static int Choose(int current, float demand, float[] cost, int row, float[] users, float[] capacity)
        {
            float bestScore = float.MaxValue;
            if (current >= 0 && capacity[current] > 0f)
            {
                float currentScore = cost[row + current] + (users[current] / capacity[current] * GameRules.LoadWeight);
                bestScore = GameRules.SwitchBelow * currentScore;
            }

            int best = -1;
            for (int b = 0; b < capacity.Length; b++)
            {
                if (b == current || capacity[b] <= 0f)
                {
                    continue;
                }

                float distance = cost[row + b];
                if (distance >= bestScore)
                {
                    continue;
                }

                float score = distance + ((users[b] + demand) / capacity[b] * GameRules.LoadWeight);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }
            }
            return best >= 0 ? best : current;
        }

        /// <summary>No cost up to 400 m, then one point per metre (§2).</summary>
        private static float DistanceCost(float dx, float dz)
        {
            float distance = (float)Math.Sqrt((dx * dx) + (dz * dz));
            return Math.Max(0f, distance - CoverageThresholds.FreeDistanceMeters);
        }
    }
}
