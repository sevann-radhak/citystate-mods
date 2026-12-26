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
            HashSet<CoverageService> planned = PlannedServices(result);
            Dictionary<CoverageService, ReliefEntry> reliefs = new();   // One relief plan per service: several groups ask for the same one
            foreach (ProblemGroup group in city.Report.Problems)
            {
                result.Add(WithRelief(FromGroup(group, city.Report.LotNeeds, city.State), group, city, planned, reliefs));
            }
            OneCardForOneFact(result);
            Advice networksFirst = NetworksFirstAdvice(city);
            if (networksFirst != null)
            {
                result.Add(networksFirst);
            }
            Advice nature = city.Report.Overview?.Settling == true ? null : NatureAdvice(city.Report.Nature);
            if (nature != null)
            {
                result.Add(nature);
            }

            bool hospitalPlanned = false;
            foreach (Advice a in result)
            {
                if (a.Service == CoverageService.Hospital && a.Plan != null)
                {
                    hospitalPlanned = true;
                    break;
                }
            }
            Advice health = HealthAdvice(city, hospitalPlanned);
            if (health != null)
            {
                result.Add(health);
            }
            result.AddRange(CrimeAdvice(city, PlannedServices(result)));
            result.AddRange(GameAlertAdvice(city.Report.GameAlerts, result, city.State?.Contract));
            for (int i = 0; i < result.Count; i++)
            {
                result[i] = WithSwitchOn(result[i], city);
            }
            for (int i = 0; i < result.Count; i++)
            {
                result[i] = WithPrivateSchool(result[i], city);   // 2.1.0: a last line only; the order and the first steps do not change
            }
            result.AddRange(BudgetLowerAdvice(city, result));
            for (int i = 0; i < result.Count; i++)
            {
                result[i] = InFireWords(result[i]);   // Last: the steps above compare the keys
            }
            return result;
        }

        /// <summary>1.7.1: a card about fire stations: it says nothing about crime, and a crime card or alert never counts it.</summary>
        public static bool IsFireCard(Advice card) => card != null && (card.Service == CoverageService.Fire || card.Group?.IsFire == true);

        /// <summary>1.7.1: the card with the words of a fire station (buildings, not users). Other cards are unchanged.</summary>
        private static Advice InFireWords(Advice card)
        {
            return !IsFireCard(card) ? card : card with
            {
                TitleKey = FireKeys.Of(card.TitleKey, true),
                CauseKey = FireKeys.Of(card.CauseKey, true),
                FixKey = FireKeys.Of(card.FixKey, true),
                NoteKey = FireKeys.Of(card.NoteKey, true),
                ConsequenceKey = FireKeys.Of(card.ConsequenceKey, true),   // 1.8.0
            };
        }

        /// <summary>
        /// Buildings of the service that are off (1.3.0): a card that asks for a new building, a crime card or the bus fleet
        /// card gets a first step "switch on the N buildings that are off", with their monthly cost when on. To switch on
        /// costs no price, so it comes before any build. Cards are unchanged when no building of the service is off.
        /// </summary>
        public static Advice WithSwitchOn(Advice card, CitySnapshot city)
        {
            if (card == null || city?.Report?.Buildings == null)
            {
                return card;
            }

            if (card.Group?.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight)
            {
                int depots = city.Report.Buildings.Count(b => b.Snapshot.IsFleet && IsOff(b));
                return depots > 0 ? WithFirst(card, new TextRef(TextKeys.SwitchOnDepots, depots)) : card;
            }

            if (card.Id != null && card.Id.StartsWith("crime|", StringComparison.Ordinal))
            {
                return card;   // 1.3.0: the crime model has its own "switch on" step with its real cut (CrimeAction.SwitchOnPolice)
            }

            CoverageService? service = card.Id == HealthId ? CoverageService.Hospital
                : card.Plan != null ? card.Service
                : null;
            if (!service.HasValue)
            {
                return card;
            }

            (int all, _) = SwitchedOff(city, service.Value);
            if (all == 0)
            {
                return card;
            }

            // Health (1.3.0): only the hospitals that are off within reach (400 m) of the homes at risk. One at a time: the
            // one with the most homes for each ₼ first, with its own cost; the others after it, while the balance allows.
            // They serve those homes; a new hospital (the plan) is only for the homes far from them, so the two are not
            // compared: both steps stay.
            if (card.Id == HealthId && HospitalOrder(city, PlacesOf(card)) is { Count: > 0 } order)
            {
                var best = order[0];
                List<TextRef> steps = new() { new TextRef(TextKeys.SwitchOnOneHospital, best.Building, best.Homes, new MoneyArg(best.Monthly)) };
                if (order.Count > 1)
                {
                    steps.Add(new TextRef(NegativeNow(city) ? TextKeys.SwitchOnMoreHospitalsNegative : TextKeys.SwitchOnMoreHospitals, order.Count - 1, order.Skip(1).Sum(o => o.Homes),
                        new MoneyArg(order.Skip(1).Sum(o => o.Monthly))));
                }
                if (card.FixFirst != null)
                {
                    steps.AddRange(card.FixFirst);
                }
                return WithNegative(card with { FixFirst = steps, FirstMonthly = best.Monthly }, city, best.Monthly);
            }

            // Only the ones near the card's places when there are some: the others do not help here. One at a time (1.3.0):
            // the one that reaches the most places for each ₼ first (without places: the most capacity for each ₼).
            var offOrder = OffOrder(city, service.Value, PlacesOf(card), NearSwitchOn);
            if (offOrder.Count == 0)
            {
                offOrder = OffOrder(city, service.Value, Array.Empty<MapTarget>(), NearSwitchOn);
            }
            int count = offOrder.Count;
            float monthly = offOrder.Sum(o => o.Monthly);

            // Switch on or build (1.3.0): a building that is off where a new one is planned gives at least the same; the cheaper
            // one over a year comes first. A plan the city cannot pay never wins.
            double switchYear = YearCost(0.0, monthly);
            bool canBuild = card.Plan != null && card.Plan.Payment?.Verdict != PayVerdict.CannotPay;
            double buildYear = card.Plan == null ? double.MaxValue : YearCost(card.Plan.Payment?.Price ?? 0.0, card.Plan.Building.MonthlyCost);
            if (canBuild && switchYear > buildYear)
            {
                TextRef later = new(TextKeys.SwitchOnLater, count, service.Value, new MoneyArg(monthly), new MoneyArg((float)buildYear));
                return card with { FixAfter = new List<TextRef> { later } };
            }

            if (monthly <= 0f)
            {
                return WithFirst(card, new TextRef(TextKeys.SwitchOnFirstNoCost, count, service.Value)) with { FirstMonthly = 0f };
            }

            var top = offOrder[0];
            List<TextRef> oneByOne = new() { new TextRef(TextKeys.SwitchOnOne, top.Building, new MoneyArg(top.Monthly)) };
            if (count > 1)
            {
                oneByOne.Add(new TextRef(NegativeNow(city) ? TextKeys.SwitchOnMoreNegative : TextKeys.SwitchOnMore, count - 1, service.Value, new MoneyArg(monthly - top.Monthly)));
            }
            if (card.FixFirst != null)
            {
                oneByOne.AddRange(card.FixFirst);
            }
            return WithNegative(card with { FixFirst = oneByOne, FirstMonthly = top.Monthly }, city, top.Monthly);
        }

        /// <summary>
        /// 2.1.0: a full public primary or high school: the private schools that homes choose near it, as a last step ("also possible").
        /// It needs the middle and high income homes of the city (2000 for primary, 3000 for high school, as the game does) and at least
        /// 30 pupils within reach. It never changes the first steps or the order.
        /// </summary>
        public static Advice WithPrivateSchool(Advice card, CitySnapshot city)
        {
            if (card?.Group == null || city?.Report?.LotNeeds == null || city.Report.Buildings == null
                || card.Group.Problem is not (ProblemId.Full or ProblemId.NearlyFull or ProblemId.OverCapacity))
            {
                return card;
            }

            int occupants = (city.Report.Overview?.Demand?.Of(TaxClass.MiddleIncome)?.Occupants ?? 0)
                + (city.Report.Overview?.Demand?.Of(TaxClass.HighIncome)?.Occupants ?? 0);
            int best = 0;
            foreach (CoverageService service in new[] { CoverageService.Elementary, CoverageService.HighSchool })
            {
                int needed = service == CoverageService.Elementary ? 2000 : 3000;
                if (occupants < needed)
                {
                    continue;
                }

                HashSet<int> fullLots = card.Group.Buildings.Where(b => b.Snapshot.Service == service).Select(b => b.Snapshot.LotIndex).ToHashSet();
                best = Math.Max(best, PrivateRelief.PupilsWithinReach(city.Report.LotNeeds, service, fullLots));
            }
            if (best < 30)
            {
                return card;
            }

            List<TextRef> after = card.FixAfter?.ToList() ?? new List<TextRef>();
            after.Add(new TextRef(TextKeys.PrivateRelief, best));
            return card with { FixAfter = after };
        }

        /// <summary>1.3.0: the monthly balance is already negative: the other buildings wait until it is positive again.</summary>
        public static bool NegativeNow(CitySnapshot city) => city.State?.MonthlyCashFlow is float flow && flow < 0f;

        /// <summary>1.3.0: from a load until the first new month the game has not confirmed the balance: no balance numbers then.</summary>
        public static bool BalanceProvisional(CitySnapshot city) => city.State?.Overview?.Finance?.Provisional == true;

        /// <summary>When switching on makes the monthly balance negative, the second step says so.</summary>
        private static Advice WithNegative(Advice result, CitySnapshot city, float monthly)
        {
            float? flow = city.State?.MonthlyCashFlow;
            if (flow.HasValue && !BalanceProvisional(city) && monthly > 0f && flow.Value - monthly < 0f)
            {
                List<TextRef> steps = result.FixFirst.ToList();
                steps.Insert(1, new TextRef(TextKeys.SwitchOnNegative, new MoneyArg(flow.Value), new MoneyArg(flow.Value - monthly)));
                result = result with { FixFirst = steps };
            }
            return result;
        }

        /// <summary>All the hospitals of <see cref="HospitalOrder"/>: count, monthly cost when on, homes reached.</summary>
        public static (int Count, float Monthly, int Homes) HospitalsToSwitchOn(CitySnapshot city, IReadOnlyList<MapTarget> homes)
        {
            var order = HospitalOrder(city, homes);
            return (order.Count, order.Sum(o => o.Monthly), order.Sum(o => o.Homes));
        }

        /// <summary>
        /// The hospitals that are off within <see cref="NearHospital"/> of the homes (1.3.0), one at a time: each time the one
        /// with the most homes not yet reached for each ₼ a month, until no other one adds a home. Each with the new homes
        /// it reaches and its monthly cost when on.
        /// </summary>
        public static List<(BuildingReport Building, int Homes, float Monthly)> HospitalOrder(CitySnapshot city, IReadOnlyList<MapTarget> homes) =>
            homes == null || homes.Count == 0 ? new() : OffOrder(city, CoverageService.Hospital, homes, NearHospital);

        /// <summary>
        /// The buildings of the service that are off (1.3.0), one at a time, best first. With places: those within the radius of
        /// a place, each time the one with the most places not yet reached for each ₼ a month, until no other one adds a place.
        /// Without places: all of them, the most capacity for each ₼ first. Each with the places it adds and its monthly cost.
        /// </summary>
        public static List<(BuildingReport Building, int Homes, float Monthly)> OffOrder(CitySnapshot city, CoverageService service,
            IReadOnlyList<MapTarget> homes, float radius)
        {
            List<(BuildingReport Building, int Homes, float Monthly)> result = new();
            if (city?.Report?.Buildings == null)
            {
                return result;
            }
            ServiceNumbers numbers = null;
            _ = city.Services?.TryGetValue(service, out numbers);
            float CostOf(BuildingReport b) => numbers == null ? 0f : BuildingAdvisor.SwitchOnCost(b.Snapshot.Jobs, b.Snapshot.BuildingBudget, numbers);
            IEnumerable<BuildingReport> offAll = city.Report.Buildings.Where(b => b.Snapshot.Service == service && !b.Snapshot.IsFleet && IsOff(b));
            if (homes == null || homes.Count == 0)
            {
                return offAll
                    .Select(b => (b, Cost: CostOf(b), Places: Math.Max(b.Snapshot.Capacity, Math.Max(b.Snapshot.ExpectedCapacity, b.Snapshot.BlockCapacity))))
                    .OrderByDescending(x => x.Places / Math.Max(1f, x.Cost))
                    .Select(x => (x.b, 0, x.Cost))
                    .ToList();
            }
            float r2 = radius * radius;
            List<(BuildingReport B, List<int> Reach)> off = offAll
                .Select(b => (b, Enumerable.Range(0, homes.Count)
                    .Where(i => ((homes[i].X - b.Snapshot.X) * (homes[i].X - b.Snapshot.X)) + ((homes[i].Z - b.Snapshot.Z) * (homes[i].Z - b.Snapshot.Z)) <= r2)
                    .ToList()))
                .Where(x => x.Item2.Count > 0)
                .ToList();
            HashSet<int> reached = new();
            while (off.Count > 0)
            {
                var best = off
                    .Select(x => (x.B, x.Reach, New: x.Reach.Count(i => !reached.Contains(i)), Cost: CostOf(x.B)))
                    .OrderByDescending(x => x.New / Math.Max(1f, x.Cost))
                    .ThenByDescending(x => x.New)
                    .First();
                if (best.New == 0)
                {
                    break;
                }
                reached.UnionWith(best.Reach);
                off.RemoveAll(x => x.B == best.B);
                result.Add((best.B, best.New, best.Cost));
            }
            return result;
        }

        /// <summary>The crime cause when police stations are built but none is on: "N police stations switched off". Null otherwise.</summary>
        public static TextRef PoliceOffWhy(CitySnapshot city)
        {
            int off = SwitchedOff(city, CoverageService.Police).Count;
            bool anyOn = city.Report.Buildings.Any(b => b.Snapshot.Service == CoverageService.Police && b.Snapshot.IsBuilt && b.Snapshot.IsOpen);
            return off > 0 && !anyOn ? new TextRef(TextKeys.CrimeWhyPoliceOff, off) : null;
        }

        /// <summary>A building that is off this close (m) to a place of the card helps there.</summary>
        public const float NearSwitchOn = 600f;

        private static IReadOnlyList<MapTarget> PlacesOf(Advice card) =>
            card.Places != null && card.Places.Count > 0 ? card.Places
            : card.Target != null ? new[] { card.Target }
            : Array.Empty<MapTarget>();

        /// <summary>
        /// 1.3.0: a "line needs more buses" card says first to switch on the bus depots that are off; without a depot no bus runs,
        /// so "add buses" comes after. Other cards are unchanged.
        /// </summary>
        public static IReadOnlyList<Advice> WithDepotsFirst(IReadOnlyList<Advice> cards, CityReport report)
        {
            int depots = report?.Buildings?.Count(b => b.Snapshot.IsFleet && IsOff(b)) ?? 0;
            if (depots == 0 || cards == null)
            {
                return cards;
            }
            // Only the first line card says it (the fleet card says it too); the others keep their own fix.
            bool said = false;
            return cards.Select(c =>
            {
                if (said || c.Id == null || !c.Id.StartsWith("transit|", StringComparison.Ordinal) || !c.Id.EndsWith("|short", StringComparison.Ordinal))
                {
                    return c;
                }
                said = true;
                return WithFirst(c, new TextRef(TextKeys.SwitchOnDepots, depots));
            }).ToList();
        }

        /// <summary>The card with this step first, before the steps it already has.</summary>
        private static Advice WithFirst(Advice card, TextRef step)
        {
            List<TextRef> steps = new() { step };
            if (card.FixFirst != null)
            {
                steps.AddRange(card.FixFirst);
            }
            return card with { FixFirst = steps };
        }

        /// <summary>The built buildings of the service that are off, and their monthly cost when they are on (0 when unknown).</summary>
        public static (int Count, float Monthly) SwitchedOff(CitySnapshot city, CoverageService service, IReadOnlyList<MapTarget> near = null)
        {
            float near2 = NearSwitchOn * NearSwitchOn;
            int count = 0;
            double monthly = 0.0;
            ServiceNumbers numbers = null;
            _ = city.Services?.TryGetValue(service, out numbers);
            foreach (BuildingReport b in city.Report.Buildings)
            {
                if (b.Snapshot.Service == service && !b.Snapshot.IsFleet && IsOff(b)
                    && (near == null || near.Count == 0 || near.Any(p => ((p.X - b.Snapshot.X) * (p.X - b.Snapshot.X)) + ((p.Z - b.Snapshot.Z) * (p.Z - b.Snapshot.Z)) <= near2)))
                {
                    count++;
                    if (numbers != null)
                    {
                        monthly += BuildingAdvisor.SwitchOnCost(b.Snapshot.Jobs, b.Snapshot.BuildingBudget, numbers);
                    }
                }
            }
            return (count, (float)monthly);
        }

        private const string HealthId = "outcomes|health";

        private static bool IsOff(BuildingReport b) => b.Snapshot.IsBuilt && !b.Snapshot.IsConstructing && !b.Snapshot.IsOpen;

        /// <summary>
        /// The relief plan of a group of full buildings (ReliefPlanner): when one of them is at its maximum size, the card
        /// proposes a new building near the homes that use it, with its site, size and the users it takes. Other cards
        /// are unchanged. Args: {0} service, {1} places, {2} blocks, {3} users that move, {4} the building they leave,
        /// {5} its usage before (%), {6} after (%), {7} lots covered, {8} average distance before, {9} after.
        /// </summary>
        private static Advice WithRelief(Advice card, ProblemGroup group, CitySnapshot city, ISet<CoverageService> planned,
            Dictionary<CoverageService, ReliefEntry> reliefs)
        {
            if (group.Problem is not (ProblemId.Full or ProblemId.OverCapacity or ProblemId.NearlyFull) || city.Services == null)
            {
                return card;
            }

            float totalCost = TotalCost(city);
            ReliefPlan best = null;
            CoverageService bestService = default;
            ISet<int> bestFull = null;
            HashSet<CoverageService> seen = new();
            foreach (BuildingReport groupBuilding in group.Buildings)
            {
                if (!groupBuilding.Snapshot.Service.HasValue || !seen.Add(groupBuilding.Snapshot.Service.Value))
                {
                    continue;
                }

                CoverageService service = groupBuilding.Snapshot.Service.Value;
                if (planned.Contains(service) || !city.Services.TryGetValue(service, out ServiceNumbers numbers))
                {
                    continue;
                }

                if (!reliefs.TryGetValue(service, out ReliefEntry entry))
                {
                    CapacityBalance balance = CapacityBalance.Of(service, city.Report.Buildings, city.Report.LotNeeds, numbers);
                    // 1.5.0 P5: a nearly full card (95 % or more, at maximum size) gets the same relief plan as a full one.
                    float minUsage = group.Problem == ProblemId.NearlyFull ? Thresholds.NearlyFull : 1f;
                    IReadOnlyList<BuildingReport> full = ReliefPlanner.FullAtMax(balance, minUsage);

                    entry = new ReliefEntry(full, ReliefPlanner.Plan(balance, full, city.Report.LotNeeds, numbers, totalCost, numbers.MaxBlocks));
                    reliefs[service] = entry;
                }

                ReliefPlan plan = entry.Plan;
                if (plan != null && (best == null || plan.UsersMoved > best.UsersMoved))
                {
                    best = plan;
                    bestService = service;
                    bestFull = new HashSet<int>();
                    foreach (BuildingReport b in entry.Full)
                    {
                        bestFull.Add(b.Snapshot.LotIndex);
                    }
                }
            }
            if (best == null)
            {
                return card;
            }

            _ = planned.Add(bestService);
            ReliefMove main = best.Moves.OrderByDescending(m => m.UsersMoved).First();
            List<LotNeedSnapshot> lots = LotsNeeding(city.Report.LotNeeds, bestService, bestFull);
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

        private sealed record ReliefEntry(IReadOnlyList<BuildingReport> Full, ReliefPlan Plan);

        private static HashSet<CoverageService> PlannedServices(List<Advice> cards)
        {
            HashSet<CoverageService> set = new();
            foreach (Advice a in cards)
            {
                if (a.Plan != null && a.Service.HasValue)
                {
                    set.Add(a.Service.Value);
                }
            }
            return set;
        }

        /// <summary>The cost of every service group. Summed in double, as the LINQ Sum of floats does.</summary>
        private static float TotalCost(CitySnapshot city)
        {
            double sum = 0.0;
            foreach (CategorySummary c in city.Report.Categories)
            {
                sum += c.Cost;
            }
            return (float)sum;
        }

        /// <summary>The lots with users that a new building must take: no building, or a full one.</summary>
        private static List<LotNeedSnapshot> LotsNeeding(IReadOnlyList<LotNeedSnapshot> all, CoverageService service, ISet<int> full)
        {
            NeedIndex index = NeedIndex.For(all);
            List<LotNeedSnapshot> lots = new();
            for (int i = 0; i < index.Count(service); i++)
            {
                ServiceNeed need = index.Need(service, i);
                if (need.Users > 0f && ServicePlanner.NeedsPlaces(need, full))
                {
                    lots.Add(index.Lot(service, i));
                }
            }
            return lots;
        }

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

                steps = OrderByValue(steps, s => CrimeStepCost(s, city, plan), s => ServiceOf(s.Action) != null && plan?.Payment?.Verdict == PayVerdict.CannotPay);
                // 1.3.0: "first this station, then the others" has its % inside, after the first station: the % is for that one only.
                List<StepLine> lines = steps.Select(s => CrimeStepText(s, city) is TextRef text && (text.Key == CrimeKeys.StepSwitchOnPoliceOneMore || text.Key == CrimeKeys.StepSwitchOnPoliceOneMoreNegative)
                    ? new StepLine(text)
                    : new StepLine(CrimeStepText(s, city), new TextRef(CrimeKeys.Cut, Rounding.Whole(s.Cut * 100f)))).ToList();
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
                List<TextRef> after = null;
                float? flow = city.State?.MonthlyCashFlow;
                if (first == CrimeAction.SwitchOnPolice && flow.HasValue && !BalanceProvisional(city) && SwitchOnMonthly(steps[0], city) is float on && on > 0f && flow.Value - on < 0f)
                {
                    after = new List<TextRef> { new TextRef(TextKeys.SwitchOnNegative, new MoneyArg(flow.Value), new MoneyArg(flow.Value - on)) };
                }
                TextRef why = PoliceOffWhy(city)   // 1.3.0: not "overloaded" when every station is off
                    ?? (first == CrimeAction.Wait
                    ? new TextRef(CrimeKeys.WhyNewHomes, steps[0].Args[0])
                    : new TextRef(CrimeKeys.Why(first)));

                cards.Add(new Advice
                {
                    Id = "crime|" + zone.Members.Min(m => m.LotIndex),
                    Domain = AdviceDomain.Services,
                    Severity = level,
                    TitleKey = title,
                    CauseKey = CrimeKeys.Cause,
                    FixKey = CrimeKeys.Fix,
                    NoteKey = note is string ? null : CrimeKeys.Note,
                    ConsequenceKey = TextKeys.ConsequenceCrime,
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
                    PlaceKinds = members.Select(m => m.IsHome ? PlaceKind.Home : PlaceKind.Building).ToList(),
                    PlaceLevels = members.Select(m => m.Security < CrimeMath.AlertSecurity ? Severity.Warning : Severity.Watch).ToList(),
                    Plan = plan,
                    FixAfter = after,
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

        /// <summary>
        /// Improve or build (1.3.0): the steps that cost money change places among themselves by crime cut for each ₼ (price + one
        /// year). Free steps and steps of unknown cost keep their place. A step the city cannot pay goes after the others. At the
        /// same value a step on an existing building comes first when it cuts at least half of the new building's cut.
        /// </summary>
        public static List<CrimeStep> OrderByValue(IReadOnlyList<CrimeStep> steps, Func<CrimeStep, double?> yearCost, Func<CrimeStep, bool> cannotPay)
        {
            List<int> slots = new();
            for (int i = 0; i < steps.Count; i++)
            {
                if (yearCost(steps[i]) is double c && c > 1.0)
                {
                    slots.Add(i);
                }
            }

            float newCut = steps.Where(s => ServiceOf(s.Action) != null).Select(s => s.Cut).DefaultIfEmpty(0f).Max();
            List<CrimeStep> costed = slots.Select(i => steps[i])
                .OrderBy(s => cannotPay(s))
                .ThenByDescending(s => Math.Round(Value(s.Cut, yearCost(s).Value), 9))
                .ThenByDescending(s => ServiceOf(s.Action) == null && s.Cut >= newCut * CrimeOutlook.ExistingShare)
                .ThenByDescending(s => s.Cut)
                .ToList();
            List<CrimeStep> result = steps.ToList();
            for (int k = 0; k < slots.Count; k++)
            {
                result[slots[k]] = costed[k];
            }
            return result;
        }

        /// <summary>The year cost of a crime step: a budget raise for 12 months, or the new building's price plus 12 months. Null when free or unknown.</summary>
        private static double? CrimeStepCost(CrimeStep step, CitySnapshot city, AdvicePlan plan)
        {
            if (ServiceOf(step.Action) != null)
            {
                return plan == null ? null : YearCost(plan.Payment?.Price ?? 0.0, plan.Building.MonthlyCost);
            }
            if (step.Action is CrimeAction.SchoolBudget or CrimeAction.PoliceBudget or CrimeAction.UniversityBudget && BuildingOf(city, step.TargetLot) is BuildingReport b)
            {
                return YearCost(0.0, BudgetRaise(b.Snapshot));
            }
            if (step.Action == CrimeAction.EducationFunding)
            {
                return YearCost(0.0, EducationFundingRaise(city));
            }
            if (step.Action == CrimeAction.SwitchOnPolice)
            {
                return YearCost(0.0, SwitchOnMonthly(step, city));
            }
            if (step.Action == CrimeAction.PoliceFunding)
            {
                return YearCost(0.0, FundingRaise(city, CoverageService.Police));
            }
            return null;
        }

        /// <summary>The monthly cost of the stations a "switch on" crime step names (Args[1]: their lots). 0 when unknown.</summary>
        public static float SwitchOnMonthly(CrimeStep step, CitySnapshot city)
        {
            if (step.Args.Count < 2 || step.Args[1] is not int[] lots || city.Services == null
                || !city.Services.TryGetValue(CoverageService.Police, out ServiceNumbers numbers))
            {
                return 0f;
            }
            double sum = 0.0;
            foreach (int lot in lots)
            {
                if (BuildingOf(city, lot) is BuildingReport b)
                {
                    sum += BuildingAdvisor.SwitchOnCost(b.Snapshot.Jobs, b.Snapshot.BuildingBudget, numbers);
                }
            }
            return (float)sum;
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
            if (step.Action == CrimeAction.SwitchOnPolice)
            {
                // 1.3.0: one station first, named, with its own cost; the others that are off near here after it.
                if (step.Args[0] is int one && one == 1 && BuildingOf(city, step.TargetLot) is BuildingReport station)
                {
                    int others = step.Args.Count > 2 && step.Args[2] is int o ? o : 0;
                    return others > 0
                        ? new TextRef(NegativeNow(city) ? CrimeKeys.StepSwitchOnPoliceOneMoreNegative : CrimeKeys.StepSwitchOnPoliceOneMore, station, new MoneyArg(SwitchOnMonthly(step, city)), others, Rounding.Whole(step.Cut * 100f))
                        : new TextRef(CrimeKeys.StepSwitchOnPoliceOne, station, new MoneyArg(SwitchOnMonthly(step, city)));
                }
                return new TextRef(CrimeKeys.Step(step.Action), step.Args[0], new MoneyArg(SwitchOnMonthly(step, city)));
            }
            if (step.Action is CrimeAction.PoliceFunding or CrimeAction.EducationFunding)
            {
                float raise = step.Action == CrimeAction.PoliceFunding ? FundingRaise(city, CoverageService.Police) : EducationFundingRaise(city);
                return raise > 0f
                    ? new TextRef(CrimeKeys.StepWithCost(step.Action), step.Args[0], new MoneyArg(raise))
                    : new TextRef(CrimeKeys.Step(step.Action), step.Args[0]);
            }

            object[] args = step.Action switch
            {
                CrimeAction.SchoolRoom or CrimeAction.SchoolBudget => new[] { Name(CoverageService.Elementary), step.Args[0] },
                CrimeAction.UniversityBudget => new[] { Name(CoverageService.University), step.Args[0] },
                CrimeAction.PoliceBudget or CrimeAction.PoliceRoom => new[] { Name(CoverageService.Police), step.Args[0] },
                _ => step.Args.ToArray(),
            };
            if (step.Action is CrimeAction.SchoolBudget or CrimeAction.PoliceBudget or CrimeAction.UniversityBudget && BuildingOf(city, step.TargetLot) is BuildingReport target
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

            List<LotNeedSnapshot> lots = LotsNearMembers(city.Report.LotNeeds, service, members);
            List<(float X, float Y, float Z)> existing = BuiltPlaces(city, service);
            if (!SitePlanner.TryPlan(lots, service, existing, out SitePlan site, _ => true) || AddsLittle(city, service, site))
            {
                return null;
            }

            float needed = UsersOf(lots, service);
            if (needed <= 0f)
            {
                return null;
            }

            return new AdvicePlan
            {
                Site = site,
                Building = BuildingAdvisor.Plan(needed, 1, numbers, TotalCost(city)),
                Lots = lots,
                ForUnserved = false,
                CashFlow = city.State.MonthlyCashFlow,
                Payment = PaymentOf(city, service, 1),
            };
        }

        /// <summary>
        /// The lots that use the service and are a member of the area or within <see cref="CrimeMath.ZoneLink"/> of one, in lot order.
        /// The members are put in a grid whose cell is that distance, so a lot looks at 3 x 3 cells and not at every member.
        /// </summary>
        private static List<LotNeedSnapshot> LotsNearMembers(IReadOnlyList<LotNeedSnapshot> all, CoverageService service, IReadOnlyList<CrimeInput> members)
        {
            float near2 = CrimeMath.ZoneLink * CrimeMath.ZoneLink;
            HashSet<int> memberLots = new();
            var x = new float[members.Count];
            var z = new float[members.Count];
            for (int i = 0; i < members.Count; i++)
            {
                memberLots.Add(members[i].LotIndex);
                x[i] = members[i].X;
                z[i] = members[i].Z;
            }
            PointGrid grid = new(x, z, CrimeMath.ZoneLink);

            NeedIndex index = NeedIndex.For(all);
            List<LotNeedSnapshot> lots = new();
            for (int i = 0; i < index.Count(service); i++)
            {
                LotNeedSnapshot l = index.Lot(service, i);
                bool near = memberLots.Contains(l.LotIndex);
                if (!near)
                {
                    int count = grid.Collect(l.X, l.Z, sorted: false);
                    for (int k = 0; k < count && !near; k++)
                    {
                        int m = grid.Found[k];
                        near = ((x[m] - l.X) * (x[m] - l.X)) + ((z[m] - l.Z) * (z[m] - l.Z)) <= near2;
                    }
                }
                if (near)
                {
                    lots.Add(l);
                }
            }
            return lots;
        }

        /// <summary>The places of the built buildings of the service.</summary>
        private static List<(float X, float Y, float Z)> BuiltPlaces(CitySnapshot city, CoverageService service)
        {
            ServiceKind kind = ServiceKinds.KindOf(service);
            List<(float X, float Y, float Z)> places = new();
            foreach (BuildingReport b in city.Report.Buildings)
            {
                if (b.Snapshot.Kind == kind && b.Snapshot.IsBuilt)
                {
                    places.Add((b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z));
                }
            }
            return places;
        }

        /// <summary>The users of the service in these lots. Summed in double, as the LINQ Sum of floats does.</summary>
        private static float UsersOf(List<LotNeedSnapshot> lots, CoverageService service)
        {
            double sum = 0.0;
            foreach (LotNeedSnapshot l in lots)
            {
                sum += l.NeedFor(service)?.Users ?? 0f;
            }
            return (float)sum;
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
            // "No hospital" while hospitals are off: say they are off (1.3.0).
            int hospitalsOff = SwitchedOff(city, CoverageService.Hospital).Count;
            List<TextRef> causes = outlook.Causes.Take(2)
                .Select(c => c.Cause == HealthCause.NoHospital && hospitalsOff > 0
                    ? new TextRef(TextKeys.HealthPartHospitalsOff, c.Points, hospitalsOff)
                    : new TextRef(HealthKeys.Part(c.Cause), c.Points))
                .ToList();
            int full = outlook.AtFullPopulation ?? 0;
            // A hospital with less than its full budget: what the full budget costs and gives comes first.
            HospitalFunding hospitalFunding = main == HealthCause.WeakHospital ? HospitalFunding.Of(city.Report) : null;
            var args = new List<object> { worst.Count, Rounding.Whole(limit), causes, full, limitPopulation };
            if (hospitalFunding != null)
            {
                args.Add(new MoneyArg((float)hospitalFunding.Monthly));
                args.Add(hospitalFunding.HealthPoints);
            }
            string level = outlook.Level == Severity.Critical ? "critical" : outlook.Level == Severity.Warning ? "warning" : "watch";

            // Improve or build (1.3.0): both options are compared by homes helped for each ₼ (price + one year of monthly cost).
            // The better one comes first; a new hospital the city cannot pay never wins.
            bool build = main is HealthCause.NoHospital or HealthCause.LongTrip;
            // Use what exists first (1.3.0): the homes within reach of a hospital that is off are served by switching it on.
            // A new hospital is planned only for the other homes.
            List<HomeAtRisk> farFromOff = worst.Where(h => !IdleNear(city, CoverageService.Hospital, h.Home.X, h.Home.Z)).ToList();
            bool offServes = farFromOff.Count < worst.Count;
            AdvicePlan newHospital = build && !hospitalPlanned && farFromOff.Count > 0 ? HospitalPlan(city, farFromOff) : null;
            List<TextRef> first = null;
            float? improveMonthly = null;
            if (build && HospitalToImprove(city, worst) is (BuildingReport near, int nearHomes) && nearHomes > 0)
            {
                double improveCost = YearCost(0.0, BudgetRaise(near.Snapshot));
                double newCost = newHospital == null ? 0.0 : YearCost(newHospital.Payment?.Price ?? 0.0, newHospital.Building.MonthlyCost);
                bool canBuild = newHospital != null && newHospital.Payment?.Verdict != PayVerdict.CannotPay;
                if (!canBuild || Value(nearHomes, improveCost) >= Value(worst.Count, newCost))
                {
                    improveMonthly = BudgetRaise(near.Snapshot);
                    first = new List<TextRef>
                    {
                        new TextRef(TextKeys.HealthFixImproveNear, near, Rounding.Whole(near.Snapshot.BuildingBudget),
                            Rounding.Whole(near.Snapshot.Workers), Rounding.Whole(near.Snapshot.Jobs)),
                    };
                    if (newHospital != null)
                    {
                        first.Add(new TextRef(TextKeys.HealthFixImproveWhy, new MoneyArg((float)improveCost), nearHomes,
                            new MoneyArg((float)newCost), worst.Count));
                    }
                }
            }

            // Health funding (1.3.0): compared by homes helped for each ₼ with the other first step and with the new hospital.
            // Not when the fix already says the full budget of the hospitals, with its cost and its points.
            if (hospitalFunding == null && HealthFunding(city, worst) is (int fundHomes, int funding, float fundMonthly))
            {
                double fundCost = YearCost(0.0, fundMonthly);
                double newCost = newHospital == null ? 0.0 : YearCost(newHospital.Payment?.Price ?? 0.0, newHospital.Building.MonthlyCost);
                bool canBuild = newHospital != null && newHospital.Payment?.Verdict != PayVerdict.CannotPay;
                if (!canBuild || Value(fundHomes, fundCost) >= Value(worst.Count, newCost))
                {
                    var line = new TextRef(TextKeys.HealthFixFunding, funding, new MoneyArg(fundMonthly), fundHomes);
                    double improveValue = first != null && improveMonthly.HasValue && HospitalToImprove(city, worst) is (BuildingReport _, int h)
                        ? Value(h, YearCost(0.0, improveMonthly.Value)) : -1.0;
                    first ??= new List<TextRef>();
                    if (Value(fundHomes, fundCost) > improveValue)
                    {
                        first.Insert(0, line);
                        improveMonthly = fundMonthly;
                    }
                    else
                    {
                        first.Add(line);
                    }
                }
            }

            return new Advice
            {
                Id = HealthId,
                Domain = AdviceDomain.Services,
                Severity = outlook.Level,
                TitleKey = HealthKeys.Title(level, worst.Count),
                CauseKey = watch ? HealthKeys.CauseWatch : HealthKeys.Cause,
                FixKey = hospitalFunding != null ? HealthKeys.Counted(HealthKeys.FixWeakHospitalFund, hospitalFunding.HealthPoints)
                    : build && offServes ? (newHospital == null ? TextKeys.HealthFixSwitchOnFirst : TextKeys.HealthFixSwitchOnThenBuild)
                    : HealthKeys.Fix(main),
                NoteKey = full > 0 ? HealthKeys.Counted(HealthKeys.Forecast, full) : null,
                ConsequenceKey = TextKeys.ConsequenceHealth,
                Args = args.ToArray(),
                FixFirst = first,
                FirstMonthly = improveMonthly ?? (float?)hospitalFunding?.Monthly,
                Category = Category.Health,
                Service = CoverageService.Hospital,
                Impact = ImpactRules.Of(Category.Health),
                Homes = worst.Count,
                Target = Centre(worst),
                Places = worst.Select(h => new MapTarget(h.Home.X, h.Home.Y, h.Home.Z)).ToList(),
                PlaceKinds = worst.Select(_ => PlaceKind.Home).ToList(),
                PlaceLevels = worst.Select(h => h.Level).ToList(),
                Plan = newHospital,
            };
        }

        /// <summary>Use what exists first (1.3.0): a new building must bring the homes at least this much closer (m) ...</summary>
        public const float SmallGainMetres = 50f;

        /// <summary>... or this share of the distance now, the larger of the two.</summary>
        public const float SmallGainShare = 0.1f;

        /// <summary>True when the new building brings the homes closer by less than 50 m or 10 % of the distance now.</summary>
        public static bool SmallGain(float before, float after) =>
            before > 0f && before - after < Math.Max(SmallGainMetres, SmallGainShare * before);

        /// <summary>
        /// A building of the service that is off, without staff or not finished, within <see cref="NearHospital"/> (400 m, the
        /// game's service reach) of the point. Switching it on, staffing or finishing it comes before a new one.
        /// </summary>
        public static bool IdleNear(CitySnapshot city, CoverageService service, float x, float z)
        {
            float r2 = NearHospital * NearHospital;
            return city.Report.Buildings.Any(b => b.Snapshot.Service == service && !b.Snapshot.IsFleet
                && (!b.Snapshot.IsOpen || b.Snapshot.IsConstructing || (b.Snapshot.Jobs > 0f && b.Snapshot.Workers <= 0f))
                && ((b.Snapshot.X - x) * (b.Snapshot.X - x)) + ((b.Snapshot.Z - z) * (b.Snapshot.Z - z)) <= r2);
        }

        /// <summary>A new building at the site adds little: an idle one of the service is near it and the homes come only a little closer.</summary>
        public static bool AddsLittle(CitySnapshot city, CoverageService service, SitePlan site) =>
            IdleNear(city, service, site.X, site.Z) && SmallGain(site.AvgDistanceBefore, site.AvgDistanceAfter);

        /// <summary>A hospital this close (m) to a home at risk can serve it: it is improved before a new one is built.</summary>
        public const float NearHospital = 400f;

        /// <summary>
        /// The open hospital within <see cref="NearHospital"/> of the most homes at risk that can give more care: jobs not filled,
        /// or full (90 % of its places) with a budget below 100 %. A hospital with free places and full staff is left out: more
        /// money does not bring it closer. Null when there is none.
        /// </summary>
        public static (BuildingReport Hospital, int Homes)? HospitalToImprove(CitySnapshot city, IReadOnlyList<HomeAtRisk> homes)
        {
            BuildingReport best = null;
            int bestCount = 0;
            float near2 = NearHospital * NearHospital;
            foreach (BuildingReport b in city.Report.Buildings)
            {
                BuildingSnapshot s = b.Snapshot;
                bool staffShort = s.Workers < s.Jobs;
                bool fullAndCut = s.BuildingBudget < 100f && s.Capacity > 0f && s.Users >= 0.9f * s.Capacity;
                if (s.Service != CoverageService.Hospital || !s.IsBuilt || !s.IsOpen || s.IsConstructing || !(staffShort || fullAndCut))
                {
                    continue;
                }

                int count = 0;
                foreach (HomeAtRisk h in homes)
                {
                    float dx = h.Home.X - s.X;
                    float dz = h.Home.Z - s.Z;
                    if ((dx * dx) + (dz * dz) <= near2)
                    {
                        count++;
                    }
                }
                if (count > bestCount)
                {
                    best = b;
                    bestCount = count;
                }
            }
            return best == null ? null : (best, bestCount);
        }

        /// <summary>A cost to compare options: the price plus one year of the monthly cost.</summary>
        public static double YearCost(double price, double monthly) => Math.Max(0.0, price) + (12.0 * Math.Max(0.0, monthly));

        /// <summary>What an option gives for each ₼: its reduction over its year cost. A free option is worth the most.</summary>
        public static double Value(double reduction, double yearCost) => reduction <= 0.0 ? 0.0 : yearCost <= 1.0 ? double.MaxValue : reduction / yearCost;

        /// <summary>
        /// The added monthly cost to raise the city funding of a service to 100 % (the budget panel): the open buildings of the
        /// service, cost x (100 - F) / F each. The funding is one value for the group, read per building (Budget.GetGlobalFunding).
        /// </summary>
        /// <remarks>1.7.1: the game has one funding for "Police &amp; Fire", so to raise it also costs more in the fire stations.</remarks>
        public static float FundingRaise(CitySnapshot city, CoverageService service) =>
            city.Report.Buildings.Where(b => (b.Snapshot.Service == service || (service == CoverageService.Police && ServiceKinds.IsFire(b.Snapshot))) && b.IsOpen && !b.Snapshot.IsFleet
                    && b.Snapshot.FundingPercent > 0f && b.Snapshot.FundingPercent < 100f)
                .Sum(b => b.Snapshot.MonthlyCost * (100f - b.Snapshot.FundingPercent) / b.Snapshot.FundingPercent);

        /// <summary>The added monthly cost to raise the education funding to 100 %: elementary, high schools and universities.</summary>
        public static float EducationFundingRaise(CitySnapshot city) =>
            FundingRaise(city, CoverageService.Elementary) + FundingRaise(city, CoverageService.HighSchool) + FundingRaise(city, CoverageService.University);

        /// <summary>
        /// Health funding (1.3.0): the homes at risk within <see cref="NearHospital"/> of an open hospital whose city funding is below
        /// 100 %, the lowest funding and the monthly cost to raise it to 100 %. Quality is in proportion to the funding. Null when none.
        /// </summary>
        public static (int Homes, int Funding, float Monthly)? HealthFunding(CitySnapshot city, IReadOnlyList<HomeAtRisk> homes)
        {
            List<BuildingReport> low = city.Report.Buildings.Where(b => b.Snapshot.Service == CoverageService.Hospital && b.IsOpen
                && !b.Snapshot.IsFleet && b.Snapshot.FundingPercent > 0f && b.Snapshot.FundingPercent < 100f).ToList();
            if (low.Count == 0 || homes == null)
            {
                return null;
            }
            float r2 = NearHospital * NearHospital;
            int helped = homes.Count(h => low.Any(b => ((h.Home.X - b.Snapshot.X) * (h.Home.X - b.Snapshot.X)) + ((h.Home.Z - b.Snapshot.Z) * (h.Home.Z - b.Snapshot.Z)) <= r2));
            return helped == 0 ? null : (helped, Rounding.Whole(low.Min(b => b.Snapshot.FundingPercent)), FundingRaise(city, CoverageService.Hospital));
        }

        /// <summary>Budget a building can go down to without a warning (the "low budget" rule warns below it).</summary>
        public const float LowerBudgetTo = Thresholds.BuildingBudgetWarning;

        /// <summary>A building uses at most this share of its places to be "underused" (1.3.0, budget advice).</summary>
        public const float UnderusedShare = 0.5f;

        /// <summary>
        /// Lower the budget (1.3.0): the monthly balance is negative, the service has no warning or critical card, and some of its
        /// open buildings use at most half of their places at a budget above 75 %. To 75 % saves cost x (B - 75) / B a month each;
        /// their quality falls by the same share (quality is in proportion to the budget). One card per service, the biggest saving first.
        /// </summary>
        public static IReadOnlyList<Advice> BudgetLowerAdvice(CitySnapshot city, IReadOnlyList<Advice> cards)
        {
            List<Advice> result = new();
            float? flow = city.State?.MonthlyCashFlow;
            if (!flow.HasValue || flow.Value >= 0f)
            {
                return result;
            }
            foreach (IGrouping<CoverageService, BuildingReport> g in city.Report.Buildings
                .Where(Underused).GroupBy(b => b.Snapshot.Service.Value))
            {
                if (HasProblem(g.Key, cards))
                {
                    continue;
                }
                if (g.Key == CoverageService.Fire)
                {
                    continue;   // 1.7.2: a fire station is placed near the buildings it serves; a lower budget lowers its quality, not a saving
                }
                List<BuildingReport> list = g.ToList();
                float saving = list.Sum(b => b.Snapshot.MonthlyCost * (b.Snapshot.BuildingBudget - LowerBudgetTo) / b.Snapshot.BuildingBudget);
                if (saving < 1f)
                {
                    continue;
                }
                result.Add(Card(g.Key, "budgetLower", Severity.Info) with
                {
                    TitleKey = TextKeys.BudgetLowerTitle,
                    CauseKey = TextKeys.BudgetLowerCause,
                    FixKey = TextKeys.BudgetLowerFix,
                    Args = new object[] { g.Key, list.Count, new MoneyArg(flow.Value), Rounding.Whole(UnderusedShare * 100f),
                        Rounding.Whole(LowerBudgetTo), new MoneyArg(saving), Rounding.Whole(100f - (LowerBudgetTo / list.Max(b => b.Snapshot.BuildingBudget) * 100f)) },
                    Impact = Impact.Economy,
                    Places = list.Select(b => new MapTarget(b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z)).ToList(),
                    Target = new MapTarget(list[0].Snapshot.X, list[0].Snapshot.Y, list[0].Snapshot.Z),
                });
            }
            return result.OrderByDescending(a => ((MoneyArg)a.Args[5]).Value).ToList();
        }

        /// <summary>An open building with a budget above 75 % that uses at most half of its places (no utility, no depot).</summary>
        public static bool Underused(BuildingReport b) =>
            b.IsOpen && b.Snapshot.IsBuilt && !b.Snapshot.IsFleet && b.Snapshot.Service.HasValue && !b.Snapshot.Category.IsUtility()
            && b.Snapshot.Capacity > 0f && b.Snapshot.MonthlyCost > 0f && b.Snapshot.BuildingBudget > LowerBudgetTo
            && b.Snapshot.Users <= b.Snapshot.Capacity * UnderusedShare;

        /// <summary>The service has a warning or critical card (its own, or crime for the police, health for hospitals).</summary>
        private static bool HasProblem(CoverageService service, IReadOnlyList<Advice> cards) =>
            // 1.3.0: "wasted money" is no problem against a lower budget: the lower budget is its saving.
            cards.Any(c => c.Severity >= Severity.Warning && c.Group?.Problem is not (ProblemId.Expenses or ProblemId.NetworkExpenses) && (c.Service == service
                || (service == CoverageService.Police && c.Id != null && c.Id.StartsWith("crime|", StringComparison.Ordinal))
                || (service == CoverageService.Hospital && c.Id == HealthId)));

        /// <summary>The added monthly cost to raise the building's budget to 100 %: cost x (100 - B) / B (LotData.GetServiceCost).</summary>
        public static float BudgetRaise(BuildingSnapshot s) =>
            s.BuildingBudget > 0f && s.BuildingBudget < 100f ? s.MonthlyCost * (100f - s.BuildingBudget) / s.BuildingBudget : 0f;

        /// <summary>A hospital for the homes at risk only (SitePlanner with those homes). Null when it cannot be planned.</summary>
        private static AdvicePlan HospitalPlan(CitySnapshot city, IReadOnlyList<HomeAtRisk> homes)
        {
            if (city.Services == null || !city.Services.TryGetValue(CoverageService.Hospital, out ServiceNumbers numbers))
            {
                return null;
            }

            ISet<int> atRisk = new HashSet<int>();
            foreach (HomeAtRisk h in homes)
            {
                atRisk.Add(h.Home.LotIndex);
            }
            List<LotNeedSnapshot> lots = new();
            foreach (LotNeedSnapshot l in city.Report.LotNeeds)
            {
                if (atRisk.Contains(l.LotIndex))
                {
                    lots.Add(l);
                }
            }
            List<(float X, float Y, float Z)> existing = BuiltPlaces(city, CoverageService.Hospital);
            if (!SitePlanner.TryPlan(lots, CoverageService.Hospital, existing, out SitePlan site, _ => true) || AddsLittle(city, CoverageService.Hospital, site))
            {
                return null;
            }

            float needed = UsersOf(lots, CoverageService.Hospital);
            if (needed <= 0f)
            {
                return null;
            }

            return new AdvicePlan
            {
                Site = site,
                Building = BuildingAdvisor.Plan(needed, BuildingAdvisor.BlocksFor(needed, numbers), numbers, TotalCost(city)),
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
                if (!category.HasValue || count <= 0 || cards.Any(a => a.Category == category.Value && a.IsProblem && !IsFireCard(a)))   // 1.7.1: a fire card does not explain low security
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
                        // Population 0: not read yet (just after a load). Built buildings of the service: it is needed (1.3.0).
                        // 1.3.2 F8: close to the mark: "get ready" (Watch); far: "not needed yet" (Info).
                        return city.State.Population.Value <= 0 ? null
                            : HasBuilt(city, service) ? null
                            : service == CoverageService.Hospital && StarNeedsHealth(city) ? PrepareForStar(city.State.Population.Value)
                            : CityStage.IsSoon(service, city.State.Population, city.State.PopulationChange30) ? Prepare(service, city.State.Population.Value)
                            : NotNeededYet(service, city.State.Population.Value);
                    }
                    ServiceDecision decision = ServicePlanner.Decide(balance, lots, numbers, TotalCost(city),
                        ServicePlanner.GrowthShare(city.State.Population, city.State.PopulationChange30));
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

        /// <summary>True when the city has a built building of the service, on or off.</summary>
        public static bool HasBuilt(CitySnapshot city, CoverageService service) =>
            city.Report.Buildings.Any(b => b.Snapshot.Service == service && !b.Snapshot.IsFleet && b.Snapshot.IsBuilt);

        /// <summary>The same mark as the "over capacity" diagnosis, so both cards agree in a small city.</summary>
        private static bool HasOverCapacity(CapacityBalance balance)
        {
            return balance.Open.Any(b => b.Snapshot.Capacity > 0f
                && b.Snapshot.Users >= b.Snapshot.Capacity * Thresholds.OverCapacity);
        }

        /// <summary>1.3.2 F8: the service is not needed yet, but soon: the city should keep a place and the money for it.</summary>
        private static Advice Prepare(CoverageService service, int population)
        {
            return Card(service, "prepare", Severity.Watch) with
            {
                TitleKey = AdviceKeys.PrepareTitle,
                CauseKey = service == CoverageService.University ? AdviceKeys.NotNeededCauseUniversity : AdviceKeys.PrepareCause,
                FixKey = AdviceKeys.PrepareFix,
                Args = new object[] { service, CityStage.ExpectedFrom(service).Value, population },
            };
        }

        /// <summary>The next star has an open health goal: the hospital card must not say "nothing to do" while the goal asks for one.</summary>
        private static bool StarNeedsHealth(CitySnapshot city)
        {
            MilestoneSnapshot s = city.Report.Overview?.Milestones;
            return s != null && !s.Cheated && s.Stars < 5 && s.Goals.Any(g => g.LabelKey == "ms_health50" && !g.Met);
        }

        /// <summary>1.3.2: the game does not expect the hospital yet, but the next star needs health: get ready for it.</summary>
        private static Advice PrepareForStar(int population)
        {
            return Prepare(CoverageService.Hospital, population) with
            {
                CauseKey = AdviceKeys.PrepareStarCause,
                FixKey = AdviceKeys.PrepareStarFix,
            };
        }

        /// <summary>
        /// 1.3.2 F8: the level of "no service". Police: Critical with a security alert of the game; Warning from 3 500 residents or with
        /// lots at risk of crime; Watch otherwise. Without the alerts (not read) or the population: Critical, as before. The university
        /// is a Warning: the game gives no alert for lacking it.
        /// </summary>
        private static Severity NoServiceLevel(CoverageService service, CitySnapshot city)
        {
            if (service == CoverageService.University)
            {
                return Severity.Warning;
            }
            if (service == CoverageService.Fire)
            {
                return Severity.Warning;   // 1.7.1: the game gives no alert and no penalty for lacking it
            }
            if (service != CoverageService.Police)
            {
                return Severity.Critical;
            }

            IReadOnlyList<int> alerts = city.State.GameAlerts;
            if (alerts == null || alerts.Count == 0 || !city.State.Population.HasValue)
            {
                return Severity.Critical;
            }
            if (GameAlerts.Count(alerts, GameAlert.Security) > 0)
            {
                return Severity.Critical;
            }
            return (city.Report.Crime?.AtRiskCount ?? 0) > 0 || city.State.Population.Value >= CityStage.PoliceWarningFrom
                ? Severity.Warning
                : Severity.Watch;
        }

        private static Advice NotNeededYet(CoverageService service, int population)
        {
            return Card(service, "notNeeded", Severity.Info) with
            {
                TitleKey = AdviceKeys.NotNeededTitle,
                // 1.3.2 F1: the university has its own cause (few residents, a high monthly cost).
                CauseKey = service == CoverageService.University ? AdviceKeys.NotNeededCauseUniversity : AdviceKeys.NotNeededCause,
                FixKey = AdviceKeys.NotNeededFix,
                Args = new object[] { service, CityStage.ExpectedFrom(service).Value, population },
            };
        }

        private static Advice NoService(CapacityBalance balance, ServiceDecision decision, CitySnapshot city)
        {
            List<LotNeedSnapshot> lots = LotsFor(balance, city.Report.LotNeeds);
            return Card(balance.Service, "noService", NoServiceLevel(balance.Service, city)) with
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
            // 1.8.0: a fire station gets no "lower its budget": it is placed near the buildings it serves.
            float saving = ServiceKinds.IsFire(b) ? 0f : CostInsight.TenPointSaving(b);
            var args = new List<object> { balance.Service, balance.Oversized, Rounding.Whole(b.Users), Rounding.Whole(b.ExpectedCapacity) };
            if (saving > 0f)
            {
                args.Add(new MoneyArg(saving));
            }
            return Card(balance.Service, "oversupply", Severity.Warning) with
            {
                TitleKey = AdviceKeys.OversupplyTitle,
                CauseKey = AdviceKeys.OversupplyCause,
                FixKey = saving > 0f ? AdviceKeys.OversupplyFixSave : AdviceKeys.OversupplyFix,
                ConsequenceKey = TextKeys.ConsequenceExpenses,
                Args = args.ToArray(),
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
        /// 1.3.2: "Police Station: more users than places" and "1 of Security: full" told the same fact twice, each with a fix.
        /// A new building with a plan: the service card stays (it has the plan) and the group card of the same full buildings goes.
        /// EXPAND of a full building of the group: the group card stays (places, price, monthly cost, View and Go) and the service
        /// card goes. With another fix (staff, funding, wait) both stay: they say different things.
        /// </summary>
        public static void OneCardForOneFact(List<Advice> cards)
        {
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                Advice shortage = cards[i];
                if (shortage.Service == null || shortage.Id == null || !shortage.Id.EndsWith("|shortage", StringComparison.Ordinal))
                {
                    continue;
                }

                BuildingReport target = shortage.Args != null && shortage.Args.Count > 3 ? shortage.Args[3] as BuildingReport : null;
                bool expand = target != null && shortage.FixKey is AdviceKeys.FixExpand or AdviceKeys.FixExpandCheaper;
                bool SameFull(Advice c) => c.Group != null && c.Group.Problem is ProblemId.Full or ProblemId.OverCapacity
                    && c.Group.Buildings.Count > 0 && c.Group.Buildings.All(b => b.Snapshot.Service == shortage.Service);
                if (shortage.Plan != null)
                {
                    cards.RemoveAll(SameFull);
                    i = Math.Min(i, cards.Count);
                }
                else if (expand && cards.Exists(c => SameFull(c) && c.Group.Buildings.Contains(target)))
                {
                    cards.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// A card of building problems. A network card (SPEC v8.5, 5) gets the capacity to add as its note:
        /// consumption × 1.15 − capacity, only at the warning load or above. Args: {0} capacity to add.
        /// </summary>
        private static Advice FromGroup(ProblemGroup group, IReadOnlyList<LotNeedSnapshot> lots, CityState state)
        {
            ISet<int> buildings = new HashSet<int>();
            foreach (BuildingReport b in group.Buildings)
            {
                buildings.Add(b.Snapshot.LotIndex);
            }
            // 1.3.2 F3: the note gives the need in percent of the capacity (the game's inspector scale), not in the mod's units.
            int? needed = null;
            if (group.IsNetwork && state?.NetworkUse != null
                && state.NetworkUse.TryGetValue(group.Category, out (float Consumption, float Capacity) use))
            {
                needed = NetworkNeed.NeededPercent(use.Consumption, use.Capacity);
            }

            // 1.3.2 F2: a full network with a building that can expand more cheaply than a new one: EXPAND it, not a new building.
            BuildingReport expand = group.IsNetwork ? NetworkChoice.Best(group.Buildings, group.NetworkLoad) : null;
            object[] args = needed.HasValue ? new object[] { needed.Value } : Array.Empty<object>();
            if (expand != null)
            {
                BuildingSnapshot s = expand.Snapshot;
                args = new object[]
                {
                    needed ?? 0,
                    expand,
                    new MoneyArg(s.ExpandPrice),
                    new MoneyArg(s.ExpandMonthlyCost - s.MonthlyCost),
                    Rounding.Whole((s.ExpandFactor - 1f) * 100f),
                };
            }

            return new Advice
            {
                NoteKey = needed.HasValue ? AdviceKeys.NoteNetworkNeed : null,
                ConsequenceKey = ProblemKeys.Consequence(group),
                Args = args,
                Target = expand == null ? null : new MapTarget(expand.Snapshot.X, expand.Snapshot.Y, expand.Snapshot.Z),
                Id = "buildings|" + group.Key,
                Domain = AdviceDomain.Services,
                Severity = group.Severity,
                TitleKey = ProblemKeys.Title(group.Problem),
                CauseKey = group.IsNetwork ? ProblemKeys.NetworkCause(group.Problem, group.Category, group.NetworkLoad) : ProblemKeys.Cause(group.Problem),
                FixKey = expand != null ? ProblemKeys.NetworkExpand : group.IsNetwork ? ProblemKeys.NetworkFix(group.Category) : ProblemKeys.Fix(group.Problem),
                Category = group.Category,
                Impact = group.IsFire ? ImpactRules.OfFire(group.Problem) : ImpactRules.Of(group.Problem, group.Category),
                // A network serves every home. Other buildings: the homes that use one of them.
                Homes = group.IsNetwork ? HomesIn(lots) : HomesOfGroup(lots, group.Category, buildings),
                Group = group,
            };
        }

        /// <summary>The homes that use a service of the category from one of the buildings.</summary>
        private static int HomesOfGroup(IReadOnlyList<LotNeedSnapshot> lots, Category category, ISet<int> buildings)
        {
            int count = 0;
            foreach (LotNeedSnapshot l in lots)
            {
                if (!l.IsResidential)
                {
                    continue;
                }

                for (int i = 0; i < l.Needs.Count; i++)
                {
                    ServiceNeed n = l.Needs[i];
                    if (n.Service.Category() == category && buildings.Contains(n.AssignedLot))
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        private static Advice Card(CoverageService service, string name, Severity severity)
        {
            return new Advice
            {
                Id = "services|" + service + "|" + name,
                Domain = AdviceDomain.Services,
                Severity = severity,
                Impact = ImpactRules.Of(service),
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
                ServiceAction.Expand => decision.CheaperThanNew ? AdviceKeys.FixExpandCheaper : AdviceKeys.FixExpand,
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
            int count = 0;
            foreach (LotNeedSnapshot l in lots)
            {
                if (l.IsResidential)
                {
                    count++;
                }
            }
            return count;
        }

        private static int HomesOf(CoverageService service, ISet<int> buildings, IEnumerable<LotNeedSnapshot> lots)
        {
            int count = 0;
            foreach (LotNeedSnapshot l in lots)
            {
                if (l.IsResidential && l.NeedFor(service) is ServiceNeed need && buildings.Contains(need.AssignedLot))
                {
                    count++;
                }
            }
            return count;
        }

        private static List<LotNeedSnapshot> LotsFor(CapacityBalance balance, IReadOnlyList<LotNeedSnapshot> all)
        {
            return LotsNeeding(all, balance.Service, ServicePlanner.FullBuildings(balance));
        }
    }
}
