using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// Advice about public services: the building problems of the diagnosis rules, and one balance card at
    /// most per service type. So two cards never propose two buildings of one type.
    /// </summary>
    public sealed class ServicesAdvisor : IAdvisor
    {
        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            List<Advice> result = new();
            foreach (CoverageService service in Enum.GetValues(typeof(CoverageService)))
            {
                // Fire is not in Early Access: it counts only when the city has a station.
                if ((service == CoverageService.Fire && !city.State.HasFireBuildings)
                    || !city.Services.TryGetValue(service, out ServiceNumbers numbers))
                {
                    continue;
                }

                Advice advice = BalanceAdvice(service, city, numbers);
                if (advice != null)
                {
                    result.Add(advice);
                }
            }

            result.AddRange(city.Report.Problems.Select(g => FromGroup(g, city.Report.LotNeeds)));
            return result;
        }

        private static Advice BalanceAdvice(CoverageService service, CitySnapshot city, ServiceNumbers numbers)
        {
            IReadOnlyList<LotNeedSnapshot> lots = city.Report.LotNeeds;
            CapacityBalance balance = CapacityBalance.Of(service, city.Report.Buildings, lots, numbers);
            switch (balance.Verdict)
            {
                case BalanceVerdict.NoService:
                case BalanceVerdict.Shortage:
                    if (CityStage.IsTooEarly(service, city.State.Population) && !HasOverCapacity(balance))
                    {
                        return NotNeededYet(service, city.State.Population.Value);
                    }
                    ServiceDecision decision = ServicePlanner.Decide(balance, lots, numbers, city.Report.Categories.Sum(c => c.Cost));
                    return balance.Verdict == BalanceVerdict.NoService
                        ? NoService(balance, decision, city)
                        : Shortage(balance, decision, city);
                case BalanceVerdict.Oversupply:
                    return Oversupply(balance, lots);
                default:
                    return null;
            }
        }

        /// <summary>The same mark as the "over capacity" diagnosis, so both cards agree in a small city.</summary>
        private static bool HasOverCapacity(CapacityBalance balance)
        {
            return balance.Open.Any(b => b.Snapshot.Capacity > 0f
                && b.Snapshot.Users > b.Snapshot.Capacity * Thresholds.OverCapacity);
        }

        private static Advice NotNeededYet(CoverageService service, int population)
        {
            return Card(service, "notNeeded", Severity.Info) with
            {
                TitleKey = AdviceKeys.NotNeededTitle,
                CauseKey = AdviceKeys.NotNeededCause,
                FixKey = AdviceKeys.NotNeededFix,
                Args = new object[] { service, CityStage.ExpectedFrom(service).Value, population },
            };
        }

        private static Advice NoService(CapacityBalance balance, ServiceDecision decision, CitySnapshot city)
        {
            List<LotNeedSnapshot> lots = LotsFor(balance, city.Report.LotNeeds);
            return Card(balance.Service, "noService", Severity.Critical) with
            {
                TitleKey = AdviceKeys.NoServiceTitle,
                CauseKey = AdviceKeys.NoServiceCause,
                FixKey = FixKeyOf(decision.Action),
                Args = new object[] { balance.Service, lots.Count, Rounding.Whole(balance.Demand), balance.Idle },
                Homes = HomesIn(lots),
                Plan = PlanOf(decision, lots, true, city),
                Target = TargetOf(decision),
            };
        }

        private static Advice Shortage(CapacityBalance balance, ServiceDecision decision, CitySnapshot city)
        {
            bool overloaded = GameRules.IsOverloaded(balance.Users, balance.Capacity);
            List<LotNeedSnapshot> lots = LotsFor(balance, city.Report.LotNeeds);
            BuildingReport staff = decision.Understaffed;
            return Card(balance.Service, "shortage", overloaded ? Severity.Critical : Severity.Warning) with
            {
                TitleKey = AdviceKeys.ShortageTitle,
                CauseKey = AdviceKeys.ShortageCause,
                FixKey = FixKeyOf(decision.Action),
                NoteKey = staff != null && decision.Action != ServiceAction.Staff ? AdviceKeys.NoteStaffFirst : null,
                Args = new object[]
                {
                    balance.Service,
                    Rounding.Whole(balance.Users),
                    Rounding.Whole(balance.Capacity),
                    decision.Action == ServiceAction.Restore ? balance.Idle : decision.Target,
                    staff,
                    Rounding.Whole(staff?.Snapshot.Workers ?? 0f),
                    Rounding.Whole(staff?.Snapshot.Jobs ?? 0f),
                },
                Homes = HomesIn(lots),
                Plan = PlanOf(decision, lots, false, city),
                Target = TargetOf(decision),
            };
        }

        private static Advice Oversupply(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> lots)
        {
            BuildingSnapshot b = balance.Oversized.Snapshot;
            return Card(balance.Service, "oversupply", Severity.Warning) with
            {
                TitleKey = AdviceKeys.OversupplyTitle,
                CauseKey = AdviceKeys.OversupplyCause,
                FixKey = AdviceKeys.OversupplyFix,
                Args = new object[] { balance.Service, balance.Oversized, Rounding.Whole(b.Users), Rounding.Whole(b.ExpectedCapacity) },
                Impact = Impact.Economy,
                Homes = HomesOf(balance.Service, new HashSet<int> { b.LotIndex }, lots),
                Target = new MapTarget(b.X, b.Y, b.Z),
            };
        }

        private static Advice FromGroup(ProblemGroup group, IReadOnlyList<LotNeedSnapshot> lots)
        {
            ISet<int> buildings = new HashSet<int>(group.Buildings.Select(b => b.Snapshot.LotIndex));
            return new Advice
            {
                Id = "buildings|" + group.Key,
                Domain = AdviceDomain.Services,
                Severity = group.Severity,
                TitleKey = ProblemKeys.Title(group.Problem),
                CauseKey = ProblemKeys.Cause(group.Problem),
                FixKey = group.IsNetwork ? ProblemKeys.NetworkFix(group.Category) : ProblemKeys.Fix(group.Problem),
                Category = group.Category,
                Impact = ImpactRules.Of(group.Problem, group.Category),
                // A network serves every home. Other buildings: the homes that use one of them.
                Homes = group.IsNetwork ? HomesIn(lots) : lots.Count(l => l.IsResidential
                    && l.Needs.Any(n => n.Service.Category() == group.Category && buildings.Contains(n.AssignedLot))),
                Group = group,
            };
        }

        private static Advice Card(CoverageService service, string name, Severity severity)
        {
            return new Advice
            {
                Id = "services|" + service + "|" + name,
                Domain = AdviceDomain.Services,
                Severity = severity,
                Impact = ImpactRules.Of(service.Category()),
                Category = service.Category(),
                Service = service,
            };
        }

        private static string FixKeyOf(ServiceAction action)
        {
            return action switch
            {
                ServiceAction.Restore => AdviceKeys.FixRestore,
                ServiceAction.Staff => AdviceKeys.FixStaff,
                ServiceAction.Improve => AdviceKeys.FixImprove,
                ServiceAction.Expand => AdviceKeys.FixExpand,
                ServiceAction.Build => AdviceKeys.FixBuild,
                _ => AdviceKeys.FixWait,
            };
        }

        private static AdvicePlan PlanOf(ServiceDecision decision, IReadOnlyList<LotNeedSnapshot> lots, bool unserved, CitySnapshot city)
        {
            return decision.Action != ServiceAction.Build
                ? null
                : new AdvicePlan
                {
                    Site = decision.Site,
                    Building = decision.Building,
                    Lots = lots,
                    ForUnserved = unserved,
                    CashFlow = city.State.MonthlyCashFlow,
                };
        }

        private static MapTarget TargetOf(ServiceDecision decision)
        {
            if (decision.Action == ServiceAction.Build)
            {
                return new MapTarget(decision.Site.X, decision.Site.Y, decision.Site.Z);
            }

            BuildingSnapshot b = decision.Target?.Snapshot;
            return b == null ? null : new MapTarget(b.X, b.Y, b.Z);
        }

        private static int HomesIn(IEnumerable<LotNeedSnapshot> lots)
        {
            return lots.Count(l => l.IsResidential);
        }

        private static int HomesOf(CoverageService service, ISet<int> buildings, IEnumerable<LotNeedSnapshot> lots)
        {
            return lots.Count(l => l.IsResidential && l.NeedFor(service) is ServiceNeed need && buildings.Contains(need.AssignedLot));
        }

        private static List<LotNeedSnapshot> LotsFor(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> all)
        {
            ISet<int> full = ServicePlanner.FullBuildings(balance);
            return all.Where(l =>
            {
                ServiceNeed need = l.NeedFor(balance.Service);
                return need != null && need.Users > 0f && ServicePlanner.NeedsPlaces(need, full);
            }).ToList();
        }
    }
}
