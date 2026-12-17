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

            // Full buildings at their maximum size: a relief building near their homes. One per service, at most.
            HashSet<CoverageService> planned = new(result.Where(a => a.Plan != null && a.Service.HasValue).Select(a => a.Service.Value));
            foreach (ProblemGroup group in city.Report.Problems)
            {
                result.Add(WithRelief(FromGroup(group, city.Report.LotNeeds, city.State), group, city, planned));
            }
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
            result.AddRange(CrimeAdvice(city, new HashSet<CoverageService>(result.Where(a => a.Plan != null && a.Service.HasValue).Select(a => a.Service.Value))));
            result.AddRange(GameAlertAdvice(city.Report.GameAlerts, result, city.State?.Contract));
            return result;
        }

        /// <summary>
        /// The relief plan of a group of full buildings (ReliefPlanner): when one of them is at its maximum size, the card
        /// proposes a new building near the homes that use it, with its site, size and the users it takes. Other cards
        /// are unchanged. Args: {0} service, {1} places, {2} blocks, {3} users that move, {4} the building they leave,
        /// {5} its usage before (%), {6} after (%), {7} lots covered, {8} average distance before, {9} after.
        /// </summary>
        private static Advice WithRelief(Advice card, ProblemGroup group, CitySnapshot city, ISet<CoverageService> planned)
        {
            if (group.Problem is not ProblemId.Full and not ProblemId.OverCapacity || city.Services == null)
            {
                return card;
            }

            float totalCost = city.Report.Categories.Sum(c => c.Cost);
            ReliefPlan best = null;
            CoverageService bestService = default;
            ISet<int> bestFull = null;
            foreach (CoverageService service in group.Buildings.Where(b => b.Snapshot.Service.HasValue).Select(b => b.Snapshot.Service.Value).Distinct())
            {
                if (planned.Contains(service) || !city.Services.TryGetValue(service, out ServiceNumbers numbers))
                {
                    continue;
                }

                CapacityBalance balance = CapacityBalance.Of(service, city.Report.Buildings, city.Report.LotNeeds, numbers);
                IReadOnlyList<BuildingReport> full = ReliefPlanner.FullAtMax(balance);
                ReliefPlan plan = ReliefPlanner.Plan(balance, full, city.Report.LotNeeds, numbers, totalCost, numbers.MaxBlocks);
                if (plan != null && (best == null || plan.UsersMoved > best.UsersMoved))
                {
                    best = plan;
                    bestService = service;
                    bestFull = new HashSet<int>(full.Select(b => b.Snapshot.LotIndex));
                }
            }
            if (best == null)
            {
                return card;
            }

            _ = planned.Add(bestService);
            ReliefMove main = best.Moves.OrderByDescending(m => m.UsersMoved).First();
            List<LotNeedSnapshot> lots = city.Report.LotNeeds
                .Where(l => l.NeedFor(bestService) is ServiceNeed n && n.Users > 0f && ServicePlanner.NeedsPlaces(n, bestFull))
                .ToList();
            return card with
            {
                FixKey = AdviceKeys.FixRelief,
                NoteKey = AdviceKeys.NoteRelief,
                Service = bestService,
                Target = new MapTarget(best.Site.X, best.Site.Y, best.Site.Z),
                Args = new object[]
                {
                    bestService, Rounding.Whole(best.Places), best.Blocks,
                    Rounding.Whole(best.UsersMoved), main.From, Rounding.Whole(main.UsageBefore * 100f), Rounding.Whole(main.UsageAfter * 100f),
                    best.Site.CoveredLots, Rounding.Whole(best.Site.AvgDistanceBefore), Rounding.Whole(best.Site.AvgDistanceAfter),
                },
                Plan = new AdvicePlan
                {
                    Site = best.Site,
                    Building = best.Building,
                    Lots = lots,
                    ForUnserved = false,
                    CashFlow = city.State.MonthlyCashFlow,
                    Payment = PaymentOf(city, bestService, best.Blocks),
                    Relief = best,
                },
            };
        }

        /// <summary>
        /// One card for each area with low security (at most <see cref="CrimeOutlook.MaxCards"/>; the last one also holds the
        /// areas that do not fit). The card says the main cause and up to three numbered steps, each with how much crime it takes
        /// away, about (the game blurs the spread of crime). A step that needs a new building gets a site from the planner; the
        /// first one also gives the card its Plan. Args: see <see cref="CrimeKeys"/>.
        /// </summary>
        /// <param name="planned">Services another card already plans a building for: their steps are left out.</param>
        private const string MiddleGoal = "ms_middle";

        public static IReadOnlyList<Advice> CrimeAdvice(CitySnapshot city, ISet<CoverageService> planned = null)
        {
            CrimeOutlook outlook = city?.Report?.Crime;
            List<Advice> cards = new();
            // The game check turned the crime steps off: the game's own Security card shows instead.
            if (outlook == null || outlook.Zones.Count == 0 || (city.State?.Contract != null && !city.State.Contract.Crime))
            {
                return cards;
            }

            planned ??= new HashSet<CoverageService>();
            int shown = Math.Min(outlook.Zones.Count, CrimeOutlook.MaxCards);
            for (int i = 0; i < shown; i++)
            {
                CrimeZone zone = outlook.Zones[i];
                bool rest = i == shown - 1 && outlook.Zones.Count > shown;
                List<CrimeInput> members = new(zone.Members);
                Severity level = zone.Level;
                if (rest)
                {
                    foreach (CrimeZone other in outlook.Zones.Skip(shown))
                    {
                        members.AddRange(other.Members);
                        level = (Severity)Math.Max((int)level, (int)other.Level);
                    }
                }

                // Steps that need a new building: the first one with a site gives the card its Plan; a service another card plans is left out.
                AdvicePlan plan = null;
                CoverageService? planService = null;
                List<CrimeStep> steps = new();
                foreach (CrimeStep step in zone.Steps)
                {
                    CoverageService? service = ServiceOf(step.Action);
                    if (service == null)
                    {
                        steps.Add(step);
                    }
                    else if (plan == null && !planned.Contains(service.Value))
                    {
                        AdvicePlan site = CrimePlan(city, service.Value, zone.Members);
                        if (site != null)
                        {
                            plan = site;
                            planService = service;
                            steps.Add(step);
                        }
                    }
                }

                List<StepLine> lines = steps.Select(s => new StepLine(CrimeStepText(s, city), new TextRef(CrimeKeys.Cut, Rounding.Whole(s.Cut * 100f)))).ToList();
                if (lines.Count == 0)
                {
                    lines.Add(new StepLine(new TextRef(CrimeKeys.StepNone)));
                }

                CrimeInput top = zone.TopEmitters.Count > 0 ? zone.TopEmitters[0].Lot : zone.Members[0];
                object note = string.Empty;
                if (zone.TopEmitters.Count > 0)
                {
                    object name = BuildingOf(city, top.LotIndex) is BuildingReport b ? b : new TextRef(CrimeKeys.OneBuilding);
                    note = new TextRef(CrimeKeys.NoteDense, name, Rounding.Whole(zone.TopEmitters[0].Share * 100f), top.Occupants);
                }
                else if (zone.PoliceAtBest && !steps.Any(s => s.Action is CrimeAction.PoliceBudget or CrimeAction.PoliceRoom or CrimeAction.NewPolice))
                {
                    note = new TextRef(CrimeKeys.NotePoliceOk);
                }

                MapTarget target = plan != null ? new MapTarget(plan.Site.X, plan.Site.Y, plan.Site.Z)
                    : steps.Count > 0 && steps[0].TargetLot >= 0 && BuildingOf(city, steps[0].TargetLot) is BuildingReport t
                        ? new MapTarget(t.Snapshot.X, t.Snapshot.Y, t.Snapshot.Z)
                        : new MapTarget(top.X, top.Y, top.Z);
                string title = rest ? CrimeKeys.TitleMany : HealthKeys.Counted(CrimeKeys.Title, members.Count);
                CrimeAction? first = steps.Count > 0 ? steps[0].Action : null;
                TextRef why = first == CrimeAction.Wait
                    ? new TextRef(CrimeKeys.WhyNewHomes, steps[0].Args[0])
                    : new TextRef(CrimeKeys.Why(first));

                cards.Add(new Advice
                {
                    Id = "crime|" + zone.Members.Min(m => m.LotIndex),
                    Domain = AdviceDomain.Services,
                    Severity = level,
                    TitleKey = title,
                    CauseKey = CrimeKeys.Cause,
                    FixKey = CrimeKeys.Fix,
                    NoteKey = note is string ? null : CrimeKeys.Note,
                    Args = new object[]
                    {
                        members.Count, Rounding.Whole(zone.MinSecurity), why, new NumberedSteps(lines), string.Empty,   // {4} was the final security: not given (the formula is not checked yet)
                        outlook.Zones.Count - shown + 1, note,
                    },
                    Category = Category.Security,
                    Service = planService ?? CoverageService.Police,
                    Impact = ImpactRules.Of(Category.Security),
                    Homes = members.Count,
                    Target = target,
                    Places = members.Select(m => new MapTarget(m.X, m.Y, m.Z)).ToList(),
                    PlaceLevels = members.Select(m => m.Security < CrimeMath.AlertSecurity ? Severity.Warning : Severity.Watch).ToList(),
                    Plan = plan,
                    CityGoal = steps.Any(s => s.Action == CrimeAction.MiddleClass)
                        && city.State.Overview?.Milestones?.Goals.Any(g => !g.Met && g.LabelKey == MiddleGoal) == true ? MiddleGoal : null,
                });
                if (planService.HasValue)
                {
                    planned.Add(planService.Value);
                }
            }
            return cards;
        }

        /// <summary>The service whose new building a step asks for. Null for the other steps.</summary>
        private static CoverageService? ServiceOf(CrimeAction action)
        {
            return action switch
            {
                CrimeAction.NewElementary => CoverageService.Elementary,
                CrimeAction.NewHighSchool => CoverageService.HighSchool,
                CrimeAction.PoliceRoom or CrimeAction.NewPolice => CoverageService.Police,
                _ => null,
            };
        }

        private static BuildingReport BuildingOf(CitySnapshot city, int lot) => city.Report.Buildings.FirstOrDefault(b => b.Snapshot.LotIndex == lot);

        /// <summary>The text of a step with its numbers; the school or station is named from the report.</summary>
        private static TextRef CrimeStepText(CrimeStep step, CitySnapshot city)
        {
            object Name(CoverageService fallback) => BuildingOf(city, step.TargetLot) is BuildingReport b ? b : fallback;
            object[] args = step.Action switch
            {
                CrimeAction.SchoolRoom or CrimeAction.SchoolBudget => new[] { Name(CoverageService.Elementary), step.Args[0] },
                CrimeAction.PoliceBudget or CrimeAction.PoliceRoom => new[] { Name(CoverageService.Police), step.Args[0] },
                _ => step.Args.ToArray(),
            };
            if (step.Action is CrimeAction.SchoolBudget or CrimeAction.PoliceBudget && BuildingOf(city, step.TargetLot) is BuildingReport target
                && step.Args.Count > 0 && step.Args[0] is int budget && budget > 0 && budget < 100)
            {
                // The monthly cost of the building grows with its budget: from B to 100 % it adds cost x (100 - B) / B (LotData.GetServiceCost).
                float raise = target.Snapshot.MonthlyCost * (100f - budget) / budget;
                if (raise > 0f)
                {
                    return new TextRef(CrimeKeys.StepWithCost(step.Action), args[0], args[1], new MoneyArg(raise));
                }
            }
            return new TextRef(CrimeKeys.Step(step.Action), args);
        }

        /// <summary>
        /// A building for the homes of the area: the site comes from the planner with the area's lots (the members and the homes
        /// within 250 m of them), one block. Null when there is no site, the service has no numbers or nobody would use it.
        /// </summary>
        private static AdvicePlan CrimePlan(CitySnapshot city, CoverageService service, IReadOnlyList<CrimeInput> members)
        {
            if (city.Services == null || !city.Services.TryGetValue(service, out ServiceNumbers numbers))
            {
                return null;
            }

            float near2 = CrimeMath.ZoneLink * CrimeMath.ZoneLink;
            List<LotNeedSnapshot> lots = city.Report.LotNeeds.Where(l => l.NeedFor(service) != null
                && members.Any(m => m.LotIndex == l.LotIndex || (((m.X - l.X) * (m.X - l.X)) + ((m.Z - l.Z) * (m.Z - l.Z)) <= near2))).ToList();
            List<(float X, float Y, float Z)> existing = city.Report.Buildings
                .Where(b => b.Snapshot.Kind == ServiceKinds.KindOf(service) && b.Snapshot.IsBuilt)
                .Select(b => (b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z))
                .ToList();
            if (!SitePlanner.TryPlan(lots, service, existing, out SitePlan site, _ => true))
            {
                return null;
            }

            float needed = lots.Sum(l => l.NeedFor(service)?.Users ?? 0f);
            if (needed <= 0f)
            {
                return null;
            }

            return new AdvicePlan
            {
                Site = site,
                Building = BuildingAdvisor.Plan(needed, 1, numbers, city.Report.Categories.Sum(c => c.Cost)),
                Lots = lots,
                ForUnserved = false,
                CashFlow = city.State.MonthlyCashFlow,
                Payment = PaymentOf(city, service, 1),
            };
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
        public static IEnumerable<Advice> GameAlertAdvice(IReadOnlyList<int> counts, IReadOnlyList<Advice> cards,
            CityAdvisor.src.Core.Robustness.ContractState contract = null)
        {
            if (contract != null && !contract.Alerts)
            {
                yield break;   // The game check: the alert list no longer matches this game version
            }

            foreach (GameAlert alert in (GameAlert[])Enum.GetValues(typeof(GameAlert)))
            {
                Category? category = GameAlerts.CategoryOf(alert);
                int count = GameAlerts.Count(counts, alert);
                if (!category.HasValue || count <= 0 || cards.Any(a => a.Category == category.Value && a.IsProblem))
                {
                    continue;
                }

                // The crime cards explain the same alert with causes: the generic card would only repeat it.
                if (alert == GameAlert.Security && cards.Any(a => a.Id != null && a.Id.StartsWith("crime|", StringComparison.Ordinal)))
                {
                    continue;
                }

                yield return new Advice
                {
                    Id = "game|" + GameAlerts.Key(alert),
                    Domain = AdviceDomain.Services,
                    Severity = Severity.Warning,
                    TitleKey = HealthKeys.Counted(HealthKeys.GameAlertTitle, count),
                    CauseKey = HealthKeys.GameAlertCause,
                    FixKey = HealthKeys.GameAlertFix(alert),
                    Args = new object[] { count, new TextRef(HealthKeys.GameAlertName(alert)) },
                    Category = category.Value,
                    Impact = ImpactRules.Of(category.Value),
                    Homes = count,
                };
            }

            IReadOnlyList<(GameAlert Alert, int Count)> others = GameAlerts.Uncovered(counts, contract?.Expenses ?? true);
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
        /// Low nature near the homes: information below 50, warning below 35. Nature is a map of the environment: trees,
        /// flowers, decorations and fences near the homes raise it (PropTool, LotUtils). {0} average, {1} percent of residents below 50.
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
                ServiceAction.Improve => decision.Target != null && !(decision.Target.Snapshot.CanExpand && GameRules.ExpandIsSafe(decision.Target.Snapshot))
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
