using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using System;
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
            return RunDetailed(service, lots, open, siteX, siteZ, newCapacity, blockCapacity).Result;
        }

        /// <summary>The same forecast, with the users of every building before and after the passes (same parameters as <see cref="Run"/>).</summary>
        public static ForecastOutcome RunDetailed(CoverageService service, IReadOnlyList<LotNeedSnapshot> lots,
            IReadOnlyList<BuildingReport> open, float siteX, float siteZ, float newCapacity, float blockCapacity)
        {
            int count = open.Count + 1;
            var x = new float[count];
            var z = new float[count];
            var capacity = new float[count];
            var expected = new float[count];
            var users = new float[count];
            var indexOfLot = new Dictionary<int, int>();
            for (int b = 0; b < open.Count; b++)
            {
                x[b] = open[b].Snapshot.X;
                z[b] = open[b].Snapshot.Z;
                capacity[b] = open[b].Snapshot.Capacity;
                expected[b] = open[b].Snapshot.ExpectedCapacity;
                indexOfLot[open[b].Snapshot.LotIndex] = b;
            }
            x[count - 1] = siteX;
            z[count - 1] = siteZ;
            capacity[count - 1] = newCapacity;
            expected[count - 1] = newCapacity;

            var demand = new List<float>();
            var distanceCost = new List<float[]>();
            var assigned = new List<int>();
            foreach (LotNeedSnapshot lot in lots)
            {
                ServiceNeed need = lot.NeedFor(service);
                if (need == null || need.Users <= 0f)
                {
                    continue;
                }

                int current = indexOfLot.TryGetValue(need.AssignedLot, out int found) ? found : -1;
                if (current >= 0)
                {
                    users[current] += need.Users;
                }

                var costs = new float[count];
                for (int b = 0; b < count; b++)
                {
                    costs[b] = DistanceCost(lot.X - x[b], lot.Z - z[b]);
                }
                demand.Add(need.Users);
                distanceCost.Add(costs);
                assigned.Add(current);
            }

            float[] before = (float[])users.Clone();
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int i = 0; i < demand.Count; i++)
                {
                    int next = Choose(assigned[i], demand[i], distanceCost[i], users, capacity);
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

        /// <summary>The building a lot uses next: the lowest score, with the game's 15 % hysteresis.</summary>
        private static int Choose(int current, float demand, float[] distanceCost, float[] users, float[] capacity)
        {
            int best = current;
            float bestScore = float.MaxValue;
            for (int b = 0; b < capacity.Length; b++)
            {
                if (b == current || capacity[b] <= 0f)
                {
                    continue;
                }

                float score = distanceCost[b] + ((users[b] + demand) / capacity[b] * GameRules.LoadWeight);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }
            }
            if (current < 0 || capacity[current] <= 0f)
            {
                return best;
            }

            float currentScore = distanceCost[current] + (users[current] / capacity[current] * GameRules.LoadWeight);
            return bestScore < GameRules.SwitchBelow * currentScore ? best : current;
        }

        /// <summary>No cost up to 400 m, then one point per metre (§2).</summary>
        private static float DistanceCost(float dx, float dz)
        {
            float distance = (float)Math.Sqrt((dx * dx) + (dz * dz));
            return Math.Max(0f, distance - CoverageThresholds.FreeDistanceMeters);
        }
    }
}
