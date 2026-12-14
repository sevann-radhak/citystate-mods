using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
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
            List<BuildingReport> all = buildings
                .Where(b => b.Snapshot.Service == service && !b.Snapshot.IsVacant)
                .ToList();
            List<BuildingReport> open = all.Where(b => b.IsOpen).ToList();
            List<ServiceNeed> needs = lots
                .Select(l => l.NeedFor(service))
                .Where(n => n != null && n.Users > 0f)
                .ToList();

            var balance = new CapacityBalance
            {
                Service = service,
                Demand = needs.Sum(n => n.Users),
                UncoveredDemand = needs.Where(n => n.IsUncovered).Sum(n => n.Users),
                Users = open.Sum(b => b.Snapshot.Users),
                Capacity = open.Sum(b => b.Snapshot.Capacity),
                Expected = open.Sum(b => b.Snapshot.ExpectedCapacity),
                Free = open.Sum(b => Math.Max(0f, b.Snapshot.Capacity - b.Snapshot.Users)),
                Open = open,
                Idle = all.Where(b => !b.IsOpen || b.Snapshot.Capacity <= 0f).ToList(),
            };
            balance.Decide(numbers.BlockCapacity);
            return balance;
        }

        /// <summary>The first verdict that matches wins.</summary>
        private void Decide(float blockCapacity)
        {
            if (Demand > 0f && !Open.Any(b => b.Snapshot.Capacity > 0f))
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
            List<BuildingReport> oversized = Open
                .Where(b => b.Snapshot.Users > 0f
                    && GameRules.IsOversized(b.Snapshot.Users, blockCapacity, b.Snapshot.ExpectedCapacity))
                .ToList();
            bool wholeType = Users < GameRules.ExpensesShare * Expected;
            if (oversized.Count == 0 && !wholeType)
            {
                Verdict = BalanceVerdict.Balanced;
                return;
            }

            Verdict = BalanceVerdict.Oversupply;
            Oversized = (oversized.Count > 0 ? oversized : Open.Where(b => b.Snapshot.ExpectedCapacity > 0f))
                .OrderBy(b => b.Snapshot.Users / b.Snapshot.ExpectedCapacity)
                .First();
        }
    }
}
