using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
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

            result.AddRange(city.Report.Problems.Select(g => FromGroup(g, city.Report.LotNeeds, city.State)));
            Advice networksFirst = NetworksFirstAdvice(city);
            if (networksFirst != null)
            {
                result.Add(networksFirst);
            }
            Advice nature = NatureAdvice(city.Report.Nature);
            if (nature != null)
            {
                result.Add(nature);
            }

            Advice health = HealthAdvice(city, result.Any(a => a.Service == CoverageService.Hospital && a.Plan != null));
            if (health != null)
            {
                result.Add(health);
            }
            result.AddRange(GameAlertAdvice(city.Report.GameAlerts, result, city.State?.SecurityAlertEducation));
            return result;
        }

        /// <summary>
        /// Homes at risk of the game's "poor healthcare" alert (SPEC v8.3, see <see cref="HomeHealth"/>). The title has
        /// the count of the worst level; the cause the game limit and the two main causes in points; the fix follows
        /// the main cause. A hospital far away or missing gets the Plan button, unless another card already plans one.
        /// Args: {0} homes, {1} limit, {2} causes, {3} homes at 30 000 residents, {4} population of the limit.
        /// </summary>
        public static Advice HealthAdvice(CitySnapshot city, bool hospitalPlanned)
        {
            HealthOutlook outlook = city.Report.Health;
            if (outlook == null || outlook.Level == Severity.Ok)
            {
                return null;
            }

            IReadOnlyList<HomeAtRisk> worst = outlook.Worst;
            int population = city.State.Population ?? 0;
            bool watch = outlook.Level == Severity.Watch;
            int limitPopulation = watch ? population + HomeHealth.GrowthResidents : population;
            float limit = HomeHealth.Limit(limitPopulation) ?? HomeHealth.MinLimit;
            HealthCause main = outlook.Causes.Count > 0 ? outlook.Causes[0].Cause : HealthCause.WeakHospital;
            List<TextRef> causes = outlook.Causes.Take(2)
                .Select(c => new TextRef(HealthKeys.Part(c.Cause), c.Points))
                .ToList();
            int full = outlook.AtFullPopulation ?? 0;
            string level = outlook.Level == Severity.Critical ? "critical" : outlook.Level == Severity.Warning ? "warning" : "watch";

            return new Advice
            {
                Id = "outcomes|health",
                Domain = AdviceDomain.Services,
                Severity = outlook.Level,
                TitleKey = HealthKeys.Title(level, worst.Count),
                CauseKey = watch ? HealthKeys.CauseWatch : HealthKeys.Cause,
                FixKey = HealthKeys.Fix(main),
                NoteKey = full > 0 ? HealthKeys.Counted(HealthKeys.Forecast, full) : null,
                Args = new object[] { worst.Count, Rounding.Whole(limit), causes, full, limitPopulation },
                Category = Category.Health,
                Service = CoverageService.Hospital,
                Impact = ImpactRules.Of(Category.Health),
                Homes = worst.Count,
                Target = Centre(worst),
                Places = worst.Select(h => new MapTarget(h.Home.X, h.Home.Y, h.Home.Z)).ToList(),
                PlaceLevels = worst.Select(h => h.Level).ToList(),
                Plan = main is HealthCause.NoHospital or HealthCause.LongTrip && !hospitalPlanned ? HospitalPlan(city, worst) : null,
            };
        }

        /// <summary>A hospital for the homes at risk only (SitePlanner with those homes). Null when it cannot be planned.</summary>
        private static AdvicePlan HospitalPlan(CitySnapshot city, IReadOnlyList<HomeAtRisk> homes)
        {
            if (city.Services == null || !city.Services.TryGetValue(CoverageService.Hospital, out ServiceNumbers numbers))
            {
                return null;
            }

            ISet<int> atRisk = new HashSet<int>(homes.Select(h => h.Home.LotIndex));
            List<LotNeedSnapshot> lots = city.Report.LotNeeds.Where(l => atRisk.Contains(l.LotIndex)).ToList();
            List<(float X, float Y, float Z)> existing = city.Report.Buildings
                .Where(b => b.Snapshot.Kind == ServiceKinds.KindOf(CoverageService.Hospital) && b.Snapshot.IsBuilt)
                .Select(b => (b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z))
                .ToList();
            if (!SitePlanner.TryPlan(lots, CoverageService.Hospital, existing, out SitePlan site, _ => true))
            {
                return null;
            }

            float needed = lots.Sum(l => l.NeedFor(CoverageService.Hospital)?.Users ?? 0f);
            if (needed <= 0f)
            {
                return null;
            }

            return new AdvicePlan
            {
                Site = site,
                Building = BuildingAdvisor.Plan(needed, BuildingAdvisor.BlocksFor(needed, numbers), numbers, city.Report.Categories.Sum(c => c.Cost)),
                Lots = lots,
                ForUnserved = false,
                CashFlow = city.State.MonthlyCashFlow,
                Payment = PaymentOf(city, CoverageService.Hospital, BuildingAdvisor.BlocksFor(needed, numbers)),
            };
        }

        /// <summary>
        /// The game's alerts (SPEC v8.3). An alert of a category with no problem card of the mod gets a warning card,
        /// so a card is never better than the game. The alerts without a card of the mod are listed on one card.
        /// </summary>
        public static IEnumerable<Advice> GameAlertAdvice(IReadOnlyList<int> counts, IReadOnlyList<Advice> cards, float? securityEducation = null)
        {
            foreach (GameAlert alert in (GameAlert[])Enum.GetValues(typeof(GameAlert)))
            {
                Category? category = GameAlerts.CategoryOf(alert);
                int count = GameAlerts.Count(counts, alert);
                if (!category.HasValue || count <= 0 || cards.Any(a => a.Category == category.Value && a.IsProblem))
                {
                    continue;
                }

                // Low education of the homes without security raises crime: the fix says so ({2}: average education).
                bool lowEducation = alert == GameAlert.Security && securityEducation.HasValue && securityEducation.Value < Thresholds.LowEducation;
                yield return new Advice
                {
                    Id = "game|" + GameAlerts.Key(alert),
                    Domain = AdviceDomain.Services,
                    Severity = Severity.Warning,
                    TitleKey = HealthKeys.Counted(HealthKeys.GameAlertTitle, count),
                    CauseKey = HealthKeys.GameAlertCause,
                    FixKey = lowEducation ? TextKeys.GameAlertFixSecurityEducation : HealthKeys.GameAlertFix(alert),
                    Args = lowEducation
                        ? new object[] { count, new TextRef(HealthKeys.GameAlertName(alert)), Rounding.Whole(securityEducation.Value) }
                        : new object[] { count, new TextRef(HealthKeys.GameAlertName(alert)) },
                    Category = category.Value,
                    Impact = ImpactRules.Of(category.Value),
                    Homes = count,
                };
            }

            IReadOnlyList<(GameAlert Alert, int Count)> others = GameAlerts.Uncovered(counts);
            if (others.Count > 0)
            {
                yield return new Advice
                {
                    Id = "game|others",
                    Domain = AdviceDomain.Services,
                    Severity = Severity.Info,
                    TitleKey = HealthKeys.OtherAlertsTitle,
                    CauseKey = HealthKeys.OtherAlertsCause,
                    FixKey = HealthKeys.OtherAlertsFix,
                    Args = new object[]
                    {
                        others.Sum(o => o.Count),
                        others.Select(o => new TextRef(HealthKeys.OtherAlertLine, new TextRef(HealthKeys.GameAlertName(o.Alert)), o.Count)).ToList(),
                    },
                    AnyCategory = true,
                    Impact = Impact.Comfort,
                };
            }
        }

        private static MapTarget Centre(IReadOnlyList<HomeAtRisk> homes)
        {
            if (homes.Count == 0)
            {
                return null;
            }

            // The home nearest the mean position: a point on the map that is a real home.
            float x = homes.Average(h => h.Home.X);
            float z = homes.Average(h => h.Home.Z);
            HomeAtRisk nearest = homes.OrderBy(h => ((h.Home.X - x) * (h.Home.X - x)) + ((h.Home.Z - z) * (h.Home.Z - z))).First();
            return new MapTarget(nearest.Home.X, nearest.Home.Y, nearest.Home.Z);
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
                    // The Expenses card of the building already says it: one card for one fact.
                    return balance.Open.Any(b => b.Diagnosis.Problem == ProblemId.Expenses) ? null : Oversupply(balance, lots);
                default:
                    return null;
            }
        }

        /// <summary>The same mark as the "over capacity" diagnosis, so both cards agree in a small city.</summary>
        private static bool HasOverCapacity(CapacityBalance balance)
        {
            return balance.Open.Any(b => b.Snapshot.Capacity > 0f
                && b.Snapshot.Users >= b.Snapshot.Capacity * Thresholds.OverCapacity);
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
                FixKey = FixKeyOf(decision),
                // {7}: blocks of the new building (the "replace" fix). {4} to {6} belong to the shortage card.
                Args = new object[] { balance.Service, lots.Count, Rounding.Whole(balance.Demand),
                    decision.Action == ServiceAction.Replace ? (object)decision.Target : balance.Idle, null, null, null, (decision.Action is ServiceAction.Build or ServiceAction.Replace ? decision.Building.Blocks : 0) },
                Homes = HomesIn(lots),
                Plan = PlanOf(balance.Service, decision, lots, true, city),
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
                FixKey = FixKeyOf(decision),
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
                    (decision.Action is ServiceAction.Build or ServiceAction.Replace ? decision.Building.Blocks : 0),
                },
                Homes = HomesIn(lots),
                Plan = PlanOf(balance.Service, decision, lots, false, city),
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

        /// <summary>
        /// Low nature near the homes: information below 50, warning below 35. The game has no park buildings: props
        /// near the homes raise it (PropTool, LotUtils). {0} average, {1} percent of residents below 50.
        /// </summary>
        public static Advice NatureAdvice(NatureSummary nature)
        {
            Severity? severity = NatureSummary.SeverityOf(nature);
            if (!severity.HasValue)
            {
                return null;
            }

            return new Advice
            {
                Id = "nature|low",
                Domain = AdviceDomain.Services,
                Severity = severity.Value,
                TitleKey = ProblemKeys.Title(ProblemId.LowNature),
                CauseKey = ProblemKeys.Cause(ProblemId.LowNature),
                FixKey = ProblemKeys.Fix(ProblemId.LowNature),
                Args = new object[] { Rounding.Whole(nature.Average), Rounding.Whole(nature.ShareBelowGood) },
                Category = Category.Nature,
                Impact = ImpactRules.Of(Category.Nature),
                Homes = nature.LowCount,
            };
        }

        /// <summary>
        /// SPEC v8.5, 5: a new city builds its networks first (the game's tutorial order: water, power, landfill). When
        /// the city has homes and one of the three networks has no built building, one information card names them.
        /// Args: {0} the missing networks.
        /// </summary>
        public static Advice NetworksFirstAdvice(CitySnapshot city)
        {
            if (city?.State == null || city.Report == null || city.State.ResidentialLots < 1)
            {
                return null;
            }

            List<TextRef> missing = new();
            foreach (Category network in new[] { Category.Water, Category.Energy, Category.Waste })
            {
                if (!city.Report.Buildings.Any(b => b.Snapshot.Category == network && b.Snapshot.IsBuilt))
                {
                    missing.Add(new TextRef(ProblemKeys.CategoryName(network)));
                }
            }
            if (missing.Count == 0)
            {
                return null;
            }

            return new Advice
            {
                Id = "services|networksFirst",
                Domain = AdviceDomain.Services,
                Severity = Severity.Info,
                TitleKey = AdviceKeys.NetworksFirstTitle,
                CauseKey = AdviceKeys.NetworksFirstCause,
                FixKey = AdviceKeys.NetworksFirstFix,
                Args = new object[] { missing },
                AnyCategory = true,
                Impact = Impact.Comfort,
            };
        }

        /// <summary>
        /// A card of building problems. A network card (SPEC v8.5, 5) gets the capacity to add as its note:
        /// consumption × 1.15 − capacity, only at the warning load or above. Args: {0} capacity to add.
        /// </summary>
        private static Advice FromGroup(ProblemGroup group, IReadOnlyList<LotNeedSnapshot> lots, CityState state)
        {
            ISet<int> buildings = new HashSet<int>(group.Buildings.Select(b => b.Snapshot.LotIndex));
            float? needed = null;
            if (group.IsNetwork && state?.NetworkUse != null
                && state.NetworkUse.TryGetValue(group.Category, out (float Consumption, float Capacity) use))
            {
                needed = NetworkNeed.Needed(use.Consumption, use.Capacity);
            }

            return new Advice
            {
                NoteKey = needed.HasValue ? AdviceKeys.NoteNetworkNeed : null,
                Args = needed.HasValue ? new object[] { Rounding.Whole(needed.Value) } : Array.Empty<object>(),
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

        private static string FixKeyOf(ServiceDecision decision)
        {
            return decision.Action switch
            {
                ServiceAction.Restore => AdviceKeys.FixRestore,
                ServiceAction.Staff => AdviceKeys.FixStaff,
                ServiceAction.Improve => decision.Target != null && !decision.Target.Snapshot.CanExpand
                    ? AdviceKeys.FixImproveNoExpand
                    : AdviceKeys.FixImprove,
                ServiceAction.Expand => AdviceKeys.FixExpand,
                ServiceAction.Build => AdviceKeys.FixBuild,
                ServiceAction.Replace => AdviceKeys.FixReplace,
                _ => AdviceKeys.FixWait,
            };
        }

        private static AdvicePlan PlanOf(CoverageService service, ServiceDecision decision, IReadOnlyList<LotNeedSnapshot> lots, bool unserved, CitySnapshot city)
        {
            return decision.Action is not ServiceAction.Build and not ServiceAction.Replace
                ? null
                : new AdvicePlan
                {
                    Site = decision.Site,
                    Building = decision.Building,
                    Lots = lots,
                    ForUnserved = unserved,
                    CashFlow = city.State.MonthlyCashFlow,
                    Payment = PaymentOf(city, service, decision.Building.Blocks),
                };
        }

        /// <summary>
        /// Can the city pay the new building now (cash or automatic loan)? The price is an estimate and a minimum: 5 per
        /// tile plus blocks × the cost of a lot (x1.3 with a garage), so the text says "about". Null when unknown.
        /// </summary>
        private static PaymentCheck PaymentOf(CitySnapshot city, CoverageService service, int blocks)
        {
            return blocks > 0 && city.Services != null && city.Services.TryGetValue(service, out ServiceNumbers n)
                ? FinanceMath.Check(city.State?.Overview?.Finance, blocks * n.CostPerLot)
                : null;
        }

        private static MapTarget TargetOf(ServiceDecision decision)
        {
            if (decision.Action is ServiceAction.Build or ServiceAction.Replace)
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
