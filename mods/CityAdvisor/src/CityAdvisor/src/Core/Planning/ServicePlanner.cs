using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Rules;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>What to do about a service type without enough places.</summary>
    public enum ServiceAction
    {
        /// <summary>No safe action was found: every new size would get a game alert.</summary>
        Wait,

        /// <summary>Open, staff or finish the buildings that exist.</summary>
        Restore,

        /// <summary>The jobs of a building are not filled; with all workers the capacity is enough.</summary>
        Staff,

        /// <summary>One building is overloaded and others have room: fund or expand that one.</summary>
        Improve,

        /// <summary>A new building is not safe: expand the nearest full one.</summary>
        Expand,

        /// <summary>One new building, checked against the game's alerts.</summary>
        Build,

        /// <summary>A new building that takes the place of a small full one beside it (SPEC v8.5): demolish, then build.</summary>
        Replace,
    }

    /// <summary>The decision for one service type: one action, and at most one new building.</summary>
    public sealed class ServiceDecision
    {
        public ServiceAction Action { get; init; }

        /// <summary>The building to staff, improve or expand. Null for the other actions.</summary>
        public BuildingReport Target { get; init; }

        /// <summary>A building with empty jobs. Filling them comes before any other action (§3).</summary>
        public BuildingReport Understaffed { get; init; }

        /// <summary>Place of the new building. Only for <see cref="ServiceAction.Build"/>.</summary>
        public SitePlan Site { get; init; }

        /// <summary>Size and cost of the new building. Only for <see cref="ServiceAction.Build"/>.</summary>
        public BuildingAdvice Building { get; init; }
    }

    /// <summary>
    /// The gate of every "build" advice: a new building is proposed only for NoService or Shortage, and only
    /// when the forecast shows no Expenses and no OverloadWarning alert. Pure logic.
    /// </summary>
    public static class ServicePlanner
    {
        /// <summary>Returns null when the verdict needs no places (Balanced or Oversupply).</summary>
        public static ServiceDecision Decide(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> lots,
            ServiceNumbers numbers, float totalServiceCost)
        {
            switch (balance.Verdict)
            {
                case BalanceVerdict.NoService:
                    return balance.Idle.Count > 0
                        ? new ServiceDecision { Action = ServiceAction.Restore }
                        : Build(balance, lots, numbers, totalServiceCost, balance.Demand, null);
                case BalanceVerdict.Shortage:
                    return ForShortage(balance, lots, numbers, totalServiceCost);
                default:
                    return null;
            }
        }

        /// <summary>True for a need that a new building must take: no building, or a full one.</summary>
        public static bool NeedsPlaces(ServiceNeed need, ISet<int> fullBuildings)
        {
            return need.IsUncovered || fullBuildings.Contains(need.AssignedLot);
        }

        /// <summary>Lot indices of the open buildings with more users than places.</summary>
        public static ISet<int> FullBuildings(CapacityBalance balance)
        {
            var set = new HashSet<int>();
            foreach (BuildingReport b in balance.Open)
            {
                if (b.Snapshot.Users > b.Snapshot.Capacity)
                {
                    set.Add(b.Snapshot.LotIndex);
                }
            }
            return set;
        }

        private static ServiceDecision ForShortage(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> lots,
            ServiceNumbers numbers, float totalServiceCost)
        {
            // §3: workers are part of the capacity, so empty jobs are checked first.
            BuildingReport understaffed = null;
            float understaffedGap = 0f;
            foreach (BuildingReport b in balance.Open)
            {
                float gap = b.Snapshot.ExpectedCapacity - b.Snapshot.Capacity;
                if (IsUnderstaffed(b) && (understaffed == null || gap.CompareTo(understaffedGap) > 0))
                {
                    understaffed = b;   // The first of the largest gaps, as OrderByDescending gives
                    understaffedGap = gap;
                }
            }
            if (understaffed != null && balance.Expected >= balance.Users)
            {
                return new ServiceDecision { Action = ServiceAction.Staff, Target = understaffed, Understaffed = understaffed };
            }

            // A closed or unfinished building gives its places back soon: a second one would then be too much.
            if (balance.Idle.Count > 0)
            {
                return new ServiceDecision { Action = ServiceAction.Restore, Understaffed = understaffed };
            }

            BuildingReport overloaded = null;
            if (balance.Free > 0f)
            {
                foreach (BuildingReport b in balance.Open)
                {
                    // The most used building that can be improved; the first one when two are equally used.
                    if (GameRules.IsOverloaded(b.Snapshot.Users, b.Snapshot.Capacity) && CanImprove(b)
                        && (overloaded == null || b.Usage.CompareTo(overloaded.Usage) > 0))
                    {
                        overloaded = b;
                    }
                }
            }
            if (overloaded != null && balance.Free > 0f)
            {
                return new ServiceDecision { Action = ServiceAction.Improve, Target = overloaded, Understaffed = understaffed };
            }

            return Build(balance, lots, numbers, totalServiceCost, balance.Users - balance.Capacity, understaffed);
        }

        private static ServiceDecision Build(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> lots,
            ServiceNumbers numbers, float totalServiceCost, float needed, BuildingReport understaffed)
        {
            ISet<int> full = FullBuildings(balance);
            List<(float X, float Y, float Z)> existing = ExistingPlaces(balance);
            bool hasSite = SitePlanner.TryPlan(lots, balance.Service, existing, out SitePlan site, n => NeedsPlaces(n, full));
            if (hasSite)
            {
                using ForecastContext context = AssignmentForecast.Prepare(balance.Service, lots, balance.Open, site.X, site.Z);   // once for every size
                for (int blocks = BuildingAdvisor.BlocksFor(needed, numbers); blocks > 0; blocks--)
                {
                    ForecastResult result = AssignmentForecast.RunDetailed(context, blocks * numbers.BlockCapacity, numbers.BlockCapacity).Result;
                    if (result == ForecastResult.Safe)
                    {
                        // SPEC v8.5, 5: a small full building beside the new site is replaced, not kept beside it.
                        BuildingReport small = ReplaceTarget(balance, site, blocks * numbers.BlockCapacity);
                        return new ServiceDecision
                        {
                            Action = small != null ? ServiceAction.Replace : ServiceAction.Build,
                            Target = small,
                            Site = site,
                            Building = BuildingAdvisor.Plan(needed, blocks, numbers, totalServiceCost),
                            Understaffed = understaffed,
                        };
                    }
                    if (result == ForecastResult.Overloaded)
                    {
                        break;   // A smaller building takes fewer users, so an overload does not go away.
                    }
                }
            }

            IEnumerable<BuildingReport> expandable = Full(balance).Where(CanExpand);
            BuildingReport target = hasSite
                ? expandable.OrderBy(b => Distance2(b, site)).FirstOrDefault()
                : expandable.OrderByDescending(b => b.Usage).FirstOrDefault();
            return new ServiceDecision
            {
                Action = target != null ? ServiceAction.Expand : ServiceAction.Wait,
                Target = target,
                Understaffed = understaffed,
            };
        }

        /// <summary>Distance in metres within which a full building counts as "beside" the new site.</summary>
        public const float ReplaceRadius = 400f;

        /// <summary>Most blocks of a building that is replaced instead of kept.</summary>
        public const int ReplaceMaxBlocks = 2;

        /// <summary>
        /// The full building to replace: within <see cref="ReplaceRadius"/> of the site, with at most
        /// <see cref="ReplaceMaxBlocks"/> blocks, and the new size at least 2 × its capacity. Null when none.
        /// </summary>
        public static BuildingReport ReplaceTarget(CapacityBalance balance, SitePlan site, float newCapacity)
        {
            return Full(balance)
                .Where(b => b.Snapshot.Floors > 0 && b.Snapshot.Floors <= ReplaceMaxBlocks
                    && b.Snapshot.ExpectedCapacity > 0f
                    && newCapacity >= 2f * b.Snapshot.ExpectedCapacity
                    && Distance2(b, site) <= ReplaceRadius * ReplaceRadius)
                .OrderBy(b => Distance2(b, site))
                .FirstOrDefault();
        }

        /// <summary>Places of the buildings of the service that exist or are being built, each building once.</summary>
        public static List<(float X, float Y, float Z)> ExistingPlaces(CapacityBalance balance)
        {
            var seen = new HashSet<BuildingReport>();
            var places = new List<(float X, float Y, float Z)>(balance.Open.Count + balance.Idle.Count);
            foreach (BuildingReport b in balance.Open)
            {
                if (seen.Add(b))
                {
                    places.Add((b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z));
                }
            }
            foreach (BuildingReport b in balance.Idle)
            {
                if (seen.Add(b))
                {
                    places.Add((b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z));
                }
            }
            return places;
        }

        private static IEnumerable<BuildingReport> Full(CapacityBalance balance)
        {
            return balance.Open.Where(b => b.Snapshot.Users > b.Snapshot.Capacity);
        }

        private static bool IsUnderstaffed(BuildingReport b)
        {
            return b.Snapshot.Workers < b.Snapshot.Jobs;
        }

        /// <summary>
        /// EXPAND is proposed only for a building that is nearly full of its expected capacity (so the extra places
        /// are used) and that the game would not mark as wasted money afterwards.
        /// </summary>
        private static bool CanExpand(BuildingReport b)
        {
            return b.Snapshot.CanExpand
                && b.Snapshot.Users >= b.Snapshot.ExpectedCapacity * Thresholds.NearlyFull
                && GameRules.ExpandIsSafe(b.Snapshot);
        }

        private static bool CanImprove(BuildingReport b)
        {
            return IsUnderstaffed(b) || CanExpand(b) || b.Snapshot.FundingPercent < Thresholds.FullFunding;
        }

        private static float Distance2(BuildingReport b, SitePlan site)
        {
            float dx = b.Snapshot.X - site.X;
            float dz = b.Snapshot.Z - site.Z;
            return (dx * dx) + (dz * dz);
        }
    }
}
