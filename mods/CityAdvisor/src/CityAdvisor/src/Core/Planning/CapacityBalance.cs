using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>State of one service type in the whole city.</summary>
    public enum BalanceVerdict
    {
        Balanced,

        /// <summary>There is demand, and no open building has capacity.</summary>
        NoService,

        /// <summary>More users than places: some homes get reduced quality (§4).</summary>
        Shortage,

        /// <summary>A building, or the whole type, is much larger than its users (§6).</summary>
        Oversupply,
    }

    /// <summary>
    /// Demand against capacity of one service type. Pure logic. The section numbers are those of
    /// GAME-MECHANICS-services.md.
    /// </summary>
    public sealed class CapacityBalance
    {
        private CapacityBalance()
        {
        }

        public CoverageService Service { get; private set; }

        public BalanceVerdict Verdict { get; private set; }

        /// <summary>Demand of all lots (§1).</summary>
        public float Demand { get; private set; }

        /// <summary>Demand of the lots without a building. In the game: no open building has capacity (§2).</summary>
        public float UncoveredDemand { get; private set; }

        /// <summary>Users of the open buildings.</summary>
        public float Users { get; private set; }

        /// <summary>Capacity of the open buildings with their present workers (§3).</summary>
        public float Capacity { get; private set; }

        /// <summary>Capacity of the open buildings with every job filled (§3).</summary>
        public float Expected { get; private set; }

        /// <summary>Free places, summed per building: one full building does not use the places of another.</summary>
        public float Free { get; private set; }

        /// <summary>Open buildings, with or without workers.</summary>
        public IReadOnlyList<BuildingReport> Open { get; private set; }

        /// <summary>Buildings that give no service now: closed, in construction, or open without capacity.</summary>
        public IReadOnlyList<BuildingReport> Idle { get; private set; }

        /// <summary>The least used building when the verdict is Oversupply. Null otherwise.</summary>
        public BuildingReport Oversized { get; private set; }

        public static CapacityBalance Of(CoverageService service, IEnumerable<BuildingReport> buildings,
            IEnumerable<LotNeedSnapshot> lots, ServiceNumbers numbers)
        {
            // Sums are made in double, as the LINQ Sum of floats does, so the numbers are the same as before.
            List<BuildingReport> open = new();
            List<BuildingReport> idle = new();
            double users = 0, capacity = 0, expected = 0, free = 0;
            foreach (BuildingReport b in buildings)
            {
                BuildingSnapshot s = b.Snapshot;
                if (s.Service != service || s.IsVacant)
                {
                    continue;
                }

                if (b.IsOpen)
                {
                    open.Add(b);
                    users += s.Users;
                    capacity += s.Capacity;
                    expected += s.ExpectedCapacity;
                    free += Math.Max(0f, s.Capacity - s.Users);
                }
                if (!b.IsOpen || s.Capacity <= 0f)
                {
                    idle.Add(b);
                }
            }

            double demand = 0, uncovered = 0;
            NeedIndex index = NeedIndex.Of(lots);
            for (int i = 0; i < index.Count(service); i++)
            {
                ServiceNeed need = index.Need(service, i);
                if (need.Users > 0f)
                {
                    demand += need.Users;
                    if (need.IsUncovered)
                    {
                        uncovered += need.Users;
                    }
                }
            }

            var balance = new CapacityBalance
            {
                Service = service,
                Demand = (float)demand,
                UncoveredDemand = (float)uncovered,
                Users = (float)users,
                Capacity = (float)capacity,
                Expected = (float)expected,
                Free = (float)free,
                Open = open,
                Idle = idle,
            };
            balance.Decide(numbers.BlockCapacity);
            return balance;
        }

        /// <summary>The first verdict that matches wins.</summary>
        private void Decide(float blockCapacity)
        {
            bool anyCapacity = false;
            foreach (BuildingReport b in Open)
            {
                if (b.Snapshot.Capacity > 0f)
                {
                    anyCapacity = true;
                    break;
                }
            }
            if (Demand > 0f && !anyCapacity)
            {
                Verdict = BalanceVerdict.NoService;
                return;
            }

            if (Users > Capacity)
            {
                Verdict = BalanceVerdict.Shortage;
                return;
            }

            // §6, rule 2: the game needs subscribers for this alert, so a building without users is left out.
            int oversizedCount = 0;
            foreach (BuildingReport b in Open)
            {
                if (b.Snapshot.Users > 0f
                    && GameRules.IsOversized(b.Snapshot.Users, blockCapacity, b.Snapshot.ExpectedCapacity))
                {
                    oversizedCount++;
                }
            }
            bool wholeType = Users < GameRules.ExpensesShare * Expected;
            if (oversizedCount == 0 && !wholeType)
            {
                Verdict = BalanceVerdict.Balanced;
                return;
            }

            Verdict = BalanceVerdict.Oversupply;

            // The least used of the oversized buildings (or of those with capacity): the first one when two are equal.
            BuildingReport least = null;
            float leastUsage = 0f;
            foreach (BuildingReport b in Open)
            {
                BuildingSnapshot s = b.Snapshot;
                bool candidate = oversizedCount > 0
                    ? s.Users > 0f && GameRules.IsOversized(s.Users, blockCapacity, s.ExpectedCapacity)
                    : s.ExpectedCapacity > 0f;
                if (!candidate)
                {
                    continue;
                }

                float usage = s.Users / s.ExpectedCapacity;
                if (least == null || usage.CompareTo(leastUsage) < 0)
                {
                    least = b;
                    leastUsage = usage;
                }
            }
            Oversized = least ?? throw new InvalidOperationException("No building to name for the oversupply.");
        }
    }
}
