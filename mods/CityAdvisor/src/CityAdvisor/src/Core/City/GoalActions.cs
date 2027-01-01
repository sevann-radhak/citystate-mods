using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>How an action of a goal plan is paid. Never invented: a cost is known only from a card or from the game's taxes.</summary>
    public enum CoachCostKind
    {
        None,
        Free,
        Monthly,
        Once,
        Taxes,
        TaxesPerPoint,
        MonthlyPerPoint,
        Props,
    }

    /// <summary>The cost of an action: <see cref="Amount"/> (price, loss or monthly) and, for a one-time cost, the <see cref="Monthly"/> that follows.</summary>
    public sealed record CoachCost(CoachCostKind Kind, double Amount = 0, double Monthly = 0, bool CannotPay = false);

    /// <summary>One thing to do for a goal: what to do, what it gives and what it costs.</summary>
    public sealed record CoachAction(TextRef Do, TextRef Effect, CoachCost Cost);

    /// <summary>"Do this": the actions of the plan of a goal, the same decisions as <see cref="GoalCoach.Plan"/> but as things to do.</summary>
    public static partial class GoalCoach
    {
        public const int MaxActions = 4;

        private static readonly CoachCost NoCost = new(CoachCostKind.None);
        private static readonly CoachCost FreeCost = new(CoachCostKind.Free);

        public static IReadOnlyList<CoachAction> Actions(MilestoneGoalView goal, CoachInputs input)
        {
            if (goal == null || goal.Met || input == null || goal.LabelKey == null)
            {
                return Array.Empty<CoachAction>();
            }

            if (input.Report?.Overview?.Settling == true)
            {
                return Array.Empty<CoachAction>();   // 1.4.0 R2: no actions from the values of the empty maps after a load
            }

            if (!input.WealthRules && IsClassGoal(goal))
            {
                return Array.Empty<CoachAction>();   // 1.6.0 §2.3: the class limits are not the game's any more
            }

            var list = new List<CoachAction>();
            switch (goal.LabelKey)
            {
                case "ms_taxes10":
                    TaxActions(list, goal, input);
                    break;
                case "ms_middle":
                    ClassActions(list, input.Economy?.Low, input, TaxClass.LowIncome, TextKeys.CityTaxLowIncome);
                    break;
                case "ms_upper5":
                case "ms_upper20":
                    ClassActions(list, input.Economy?.Middle, input, TaxClass.MiddleIncome, TextKeys.CityTaxMiddleIncome);
                    break;
                case "ms_education60":
                case "ms_education90":
                    EducationActions(list, goal, input);
                    break;
                case "ms_schools":
                    SchoolActions(list, input);
                    break;
                case "ms_debt":
                    DebtActions(list, goal, input);
                    break;
                case "ms_health50":
                    HealthActions(list, input);
                    break;
                case "ms_qol70":
                case "ms_qol90":
                case "ms_rank":
                    PulseActions(list, input, 14, 3);
                    break;
                case "ms_traffic":
                case "ms_utilities":
                    PulseActions(list, input, 26, 3);
                    break;
                case "ms_unemployment":
                    PulseActions(list, input, 33, 3);
                    Add(list, new TextRef(CoachKeys.DoJobs), null, FreeCost);
                    break;
                default:
                    if (goal.LabelKey.StartsWith("ms_pop", StringComparison.Ordinal))
                    {
                        // 1.4.0 R8: residents come for jobs. With unemployment and businesses asking for land, jobs go first,
                        // and more homes would only add jobless residents.
                        bool jobsFirst = JobsLimitGrowth(input.Economy);
                        if (jobsFirst)
                        {
                            Add(list, new TextRef(CoachKeys.DoJobs), null, FreeCost);
                        }
                        PulseActions(list, input, 14, 3);
                        if (input.Economy != null && input.Economy.ResidentialDemand > 0f && !jobsFirst)
                        {
                            Add(list, new TextRef(CoachKeys.DoHomes), null, FreeCost);
                        }
                    }
                    break;
            }
            // 1.3.0: the cheapest first. Free steps, then small or tax costs, then monthly and one-time costs; what the city cannot
            // pay now goes last (the order is stable: the weakest part first inside a group).
            int cap = goal.LabelKey == "ms_taxes10" ? MaxTaxActions : MaxActions;   // 1.5.0 P2: the tax goal has more steps
            return list.OrderBy(a => CostRank(a.Cost)).Take(cap).ToList();
        }

        private static int CostRank(CoachCost cost) => cost.CannotPay ? 4 : cost.Kind switch
        {
            CoachCostKind.Free => 0,
            CoachCostKind.Props => 1,
            CoachCostKind.None => 2,
            CoachCostKind.Taxes or CoachCostKind.TaxesPerPoint or CoachCostKind.MonthlyPerPoint => 2,
            _ => 3,
        };

        /// <summary>Adds an action. A second action with the same text is dropped (the first wins).</summary>
        private static void Add(List<CoachAction> list, TextRef doText, TextRef effect, CoachCost cost)
        {
            if (!list.Any(a => a.Do.Key == doText.Key))
            {
                list.Add(new CoachAction(doText, effect, cost ?? NoCost));
            }
        }

        /// <summary>The cost of the first card of a category that spends money: its price and its monthly cost. None without one.</summary>
        public static CoachCost CostOf(IReadOnlyList<Advice> cards, Category category)
        {
            return CostOfCard(cards?.FirstOrDefault(a => a.Category == category && !a.AnyCategory && (a.FirstMonthly.HasValue || a.Spend != null)));
        }

        /// <summary>1.3.2 F1: the cost of the first card of one service (a school, a hospital): not the first card of its category. None without one.</summary>
        public static CoachCost CostOf(IReadOnlyList<Advice> cards, CoverageService service)
        {
            return CostOfCard(cards?.FirstOrDefault(a => a.Service == service && (a.FirstMonthly.HasValue || a.Spend != null)));
        }

        private static CoachCost CostOfCard(Advice card)
        {
            if (card?.FirstMonthly is float first)
            {
                // The card's first step is not the plan (switch on, raise a budget): its cost, not the price of a new building (1.3.0).
                return first > 0f ? new CoachCost(CoachCostKind.Monthly, first) : new CoachCost(CoachCostKind.Free);
            }
            return card?.Spend == null
                ? NoCost
                : new CoachCost(CoachCostKind.Once, card.Spend.Pay?.Price ?? 0.0, card.Spend.Monthly, card.Spend.Pay?.Verdict == PayVerdict.CannotPay);
        }

        // ---- Residential taxes at the goal ----

        /// <summary>
        /// The residential tax goal (1.5.0): up to 6 steps, one more than the general cap, so the free step, one step per class,
        /// the funding step and the cut or debt step fit.
        /// </summary>
        public const int MaxTaxActions = 6;

        private static void TaxActions(List<CoachAction> list, MilestoneGoalView goal, CoachInputs input)
        {
            FinanceSnapshot f = input.Finance;
            if (f == null)
            {
                return;
            }

            List<TaxLine> over = f.Taxes
                .Where(t => t.Class is TaxClass.LowIncome or TaxClass.MiddleIncome or TaxClass.HighIncome && t.Rate > goal.Target && t.Rate > 0f)
                .ToList();
            if (over.Count == 0)
            {
                return;
            }

            // 1.5.0 P2a: a residential class that nobody pays (income 0) goes to the goal for nothing. The first step, with or without
            // a negative balance: the game's goal follows the highest residential rate, so this one alone can keep the goal at its rate.
            foreach (TaxLine t in over.Where(t => t.Income <= 0f))
            {
                list.Add(new CoachAction(new TextRef(CoachKeys.DoTaxClassFree, new TextRef(ClassNameKey(t.Class)), Rounding.Whole(goal.Target)),
                    null, FreeCost));
            }

            float perPoint = over.Sum(t => t.Income / t.Rate);
            float loss = over.Sum(t => t.Income * (t.Rate - goal.Target) / t.Rate);
            float flow = (float)f.MonthlyCashFlow;
            bool negative = flow - loss < 0f;

            if (negative)
            {
                float oversized = OversizedCost(input.Report);
                if (oversized > 0f)
                {
                    float saving = OversizedSaving(input.Report);
                    if (saving > 0f)
                    {
                        Add(list, new TextRef(CoachKeys.DoCutWasteTen), new TextRef(CoachKeys.EffectCutWasteTen, new MoneyArg(oversized), new MoneyArg(saving)), FreeCost);
                    }
                    else
                    {
                        Add(list, new TextRef(CoachKeys.DoCutWaste), new TextRef(CoachKeys.EffectCutWaste, new MoneyArg(oversized)), FreeCost);
                    }
                }
                DebtRateChange lower = MoneyPlans.LowerDebtRate(f, loss - flow);
                if (lower != null)
                {
                    int? slower = MoneyPlans.MonthsToShare(0.5, lower.To);
                    TextRef debtEffect = slower.HasValue
                        ? new TextRef(CoachKeys.EffectDebtRateDown, new MoneyArg((float)lower.Monthly), slower.Value, MoneyPlans.MonthsToShare(0.5, lower.From) ?? 0)
                        : new TextRef(CoachKeys.EffectDebtRateStop, new MoneyArg((float)lower.Monthly));
                    Add(list, new TextRef(CoachKeys.DoDebtRateDown, lower.From, lower.To), debtEffect, FreeCost);
                }
            }

            // 1.5.0 P2b: one step per class that pays, the cheapest first: its cost is the income it loses (income is in proportion to the rate).
            foreach (TaxLine t in over.Where(t => t.Income > 0f).OrderBy(t => t.Income * (t.Rate - goal.Target) / t.Rate))
            {
                float cost = t.Income * (t.Rate - goal.Target) / t.Rate;
                TextRef effect = t.Class == TaxClass.LowIncome && input.Economy?.Low is ClassStats low
                    ? new TextRef(CoachKeys.EffectWealthPerPoint, Round1(MoneyPlans.WealthPerTaxPoint(low.AvgProductivity)))
                    : null;
                list.Add(new CoachAction(new TextRef(CoachKeys.DoTaxClassTo, new TextRef(ClassNameKey(t.Class)), Rounding.Whole(goal.Target)),
                    effect, new CoachCost(CoachCostKind.Taxes, cost)));
            }

            // 1.5.0 P2c: the steps leave the balance negative: a point on a business tax pays for them.
            if (negative)
            {
                AddFundingStep(list, input, f);
            }

            if (!negative)
            {
                return;
            }

            int points = perPoint > 0f && flow > 0f ? (int)Math.Floor(flow / perPoint) : 0;
            if (points >= 1)
            {
                ClassStats low = input.Economy?.Low;
                TextRef effect = low == null
                    ? null
                    : new TextRef(CoachKeys.EffectWealthPerPoint, Round1(MoneyPlans.WealthPerTaxPoint(low.AvgProductivity)));
                Add(list, new TextRef(HealthKeys.Counted(CoachKeys.DoTaxPoints, points), points), effect, new CoachCost(CoachCostKind.TaxesPerPoint, perPoint));
            }
        }

        /// <summary>Name of a residential class in the texts ("low-income").</summary>
        private static string ClassNameKey(TaxClass c) => c switch
        {
            TaxClass.LowIncome => TextKeys.CityTaxLowIncome,
            TaxClass.MiddleIncome => TextKeys.CityTaxMiddleIncome,
            _ => TextKeys.CityTaxHighIncome,
        };

        /// <summary>
        /// 1.5.0 P2c: +1 point on the business tax that pays the most per point, with the gain (income / rate) and the investment it
        /// takes (game rule SectorInvestment: 1/160 of the sector's target jobs). A sector in surplus or at risk of abandonment is never
        /// chosen: a lower target would push it towards abandonment. No other sector: no step.
        /// </summary>
        public static TaxLine FundingSector(CoachInputs input, FinanceSnapshot f)
        {
            DemandSnapshot demand = input.Report?.Overview?.Demand;
            if (demand == null || f?.Taxes == null)
            {
                return null;
            }

            TaxLine best = null;
            foreach (TaxLine t in f.Taxes.Where(t => t.Class >= TaxClass.BasicRetail && t.Rate > 0f && t.Income > 0f))
            {
                DemandLine line = demand.Of(t.Class);
                if (line == null)
                {
                    continue;
                }

                DemandState state = DemandMath.StateOf(line);
                if (state is DemandState.Risk or DemandState.Surplus)   // A higher tax lowers the sector's target jobs: never where it already has too many
                {
                    continue;
                }

                // The most money per point wins: a point on a small sector pays almost nothing (playtest 1.5.0, San Donato).
                if (best == null || t.Income / t.Rate > best.Income / best.Rate)
                {
                    best = t;
                }
            }
            return best;
        }

        private static void AddFundingStep(List<CoachAction> list, CoachInputs input, FinanceSnapshot f)
        {
            TaxLine sector = FundingSector(input, f);
            if (sector == null)
            {
                return;
            }

            double gain = sector.Income / sector.Rate;
            var action = new TextRef(CoachKeys.DoFundingTax, new TextRef(BusinessClassKey(sector.Class)));

            // Design 2.3: the investment that a point takes comes from the copy, only while the copy matches the game (self-test).
            if (FinanceMath.InvestmentMatches(sector.GameInvestment, sector.RateWithLand ?? sector.Rate) == false)   // 2.7.0 G5: the game's rate with the land points
            {
                list.Add(new CoachAction(action, new TextRef(CoachKeys.EffectFundingUnknown, new MoneyArg((float)gain)), NoCost));
                return;
            }

            double drop = FinanceMath.SectorInvestmentDrop(sector.RateWithLand ?? sector.Rate) * 100.0;
            list.Add(new CoachAction(action,
                new TextRef(CoachKeys.EffectFundingGain, new MoneyArg((float)gain), Round1((float)drop)), NoCost));
        }

        // ---- Middle and high income classes ----

        private static void ClassActions(List<CoachAction> list, ClassStats s, CoachInputs input, TaxClass taxClass, string className)
        {
            if (s == null || s.Lots <= 0)
            {
                return;
            }

            foreach ((float points, Brake kind, CoachStep _) in Brakes(s))
            {
                // 1.5.0 P1: on the middle goal the effect also says the points of the goal (the low-income homes gain the wealth).
                float? goalPoints = taxClass == TaxClass.LowIncome ? MiddleGoal.PointsOf(input.Homes, points) : null;
                TextRef effect = goalPoints is float gp ? WealthGoalEffect(points, gp) : new(CoachKeys.EffectWealth, Rounding.Whole(points));
                switch (kind)
                {
                    case Brake.Productivity:
                        Add(list, new TextRef(CoachKeys.DoEducation), effect, CostOf(input.Cards, Category.Education));
                        break;
                    case Brake.Health:
                        Add(list, new TextRef(CoachKeys.DoHealthCard), effect, CostOf(input.Cards, Category.Health));
                        break;
                    case Brake.Commute:
                        Add(list, new TextRef(CoachKeys.DoCommute), effect, NoCost);
                        break;
                    case Brake.Housing:
                        break;   // No action yet: the housing cause is explained in P1
                    default:
                        // The brake counts the whole tax; the action is one point, so its effect is the one of a point.
                        double one = FinanceMath.TaxPerPoint(input.Finance, taxClass);
                        Add(list, new TextRef(CoachKeys.DoTaxOne, new TextRef(className)),
                            new TextRef(CoachKeys.EffectWealthPerPoint, Round1(MoneyPlans.WealthPerTaxPoint(s.AvgProductivity))),
                            one > 0.0 ? new CoachCost(CoachCostKind.TaxesPerPoint, one) : NoCost);
                        break;
                }
            }
        }

        /// <summary>1.5.0 P1: "Up to +N wealth per home: +M points of the goal", or "less than 1 point" when it rounds to 0.</summary>
        private static TextRef WealthGoalEffect(float points, float goalPoints)
        {
            int whole = Rounding.Whole(goalPoints);
            return whole >= 1
                ? new TextRef(HealthKeys.Counted(CoachKeys.EffectWealthGoal, whole), Rounding.Whole(points), whole)
                : new TextRef(CoachKeys.EffectWealthGoalLess, Rounding.Whole(points));
        }

        // ---- Education and schools ----


        private static void EducationActions(List<CoachAction> list, MilestoneGoalView goal, CoachInputs input)
        {
            CityEconomy e = input.Economy;
            if (e == null)
            {
                return;
            }

            TextRef quality = new(CoachKeys.EffectSchoolQuality);
            List<BuildingReport> full = ReportsOf(input.Report, e.Schools.Where(s => s.Usage > 1f).Select(s => s.Lot));
            List<BuildingReport> expandable = full.Where(b => b.Snapshot.CanExpand && GameRules.ExpandIsSafe(b.Snapshot) && b.Snapshot.ExpandCapacity > b.Snapshot.ExpectedCapacity).ToList();
            if (expandable.Count > 0)
            {
                double price = expandable.Sum(b => (double)b.Snapshot.ExpandPrice);
                double monthly = expandable.Sum(b => (double)CityAdvisor.src.Core.Planning.NetworkChoice.AddedMonthly(b.Snapshot));
                Add(list, new TextRef(CoachKeys.DoExpandSchools, expandable), quality, new CoachCost(CoachCostKind.Once, price, monthly));
            }
            if (full.Count > expandable.Count)
            {
                Add(list, new TextRef(CoachKeys.DoNewSchool), quality, CostOf(input.Cards, Category.Education));
            }

            // 1.3.2 F1: the levels in order. A missing level is the next step; each one costs what its own card says.
            if (!e.HasElementary)
            {
                Add(list, new TextRef(CoachKeys.DoElementary), null, CostOf(input.Cards, CoverageService.Elementary));
            }
            else if (!e.HasHighSchool)
            {
                Add(list, new TextRef(CoachKeys.DoHighSchool), new TextRef(CoachKeys.EffectHighSchool), CostOf(input.Cards, CoverageService.HighSchool));
            }

            // The university only with a high school, and only for the 90 goal: without it the education stops at 80.
            if (e.HasHighSchool && e.NoUniversityShare > 20f && goal.LabelKey == "ms_education90")
            {
                Add(list, new TextRef(CoachKeys.DoUniversity), new TextRef(CoachKeys.EffectUniversity, Rounding.Whole(e.NoUniversityShare)), CostOf(input.Cards, CoverageService.University));
            }
        }

        private static void SchoolActions(List<CoachAction> list, CoachInputs input)
        {
            CityEconomy e = input.Economy;
            if (e == null)
            {
                return;
            }

            List<SchoolStats> low = e.Schools.Where(s => s.SocioEconomic < 40f).ToList();
            List<BuildingReport> reports = ReportsOf(input.Report, low.Select(s => s.Lot));
            if (low.Count > 0 && reports.Count > 0)
            {
                Add(list, new TextRef(CoachKeys.DoMixHomes, reports), new TextRef(CoachKeys.EffectSchoolQuality), FreeCost);
            }
        }

        // ---- Debt, health and the pulse ----

        private static void DebtActions(List<CoachAction> list, MilestoneGoalView goal, CoachInputs input)
        {
            FinanceSnapshot f = input.Finance;
            double? ratio = f?.DebtToGdp;
            if (f == null || !ratio.HasValue || ratio.Value <= goal.Target)
            {
                return;
            }

            DebtRateChange raise = MoneyPlans.RaiseDebtRate(f);
            if (raise != null)
            {
                double share = goal.Target / ratio.Value;
                int months = MoneyPlans.MonthsToShare(share, raise.To) ?? 0;
                int? now = MoneyPlans.MonthsToShare(share, raise.From);
                Add(list, new TextRef(CoachKeys.DoDebtRateUp, raise.From, raise.To),
                    now.HasValue ? new TextRef(MonthKeys.Of(CoachKeys.EffectDebtSooner, months), months, now.Value) : new TextRef(MonthKeys.Of(CoachKeys.EffectDebtSoonerZero, months), months),
                    new CoachCost(CoachCostKind.Monthly, raise.Monthly));
            }
        }

        private static void HealthActions(List<CoachAction> list, CoachInputs input)
        {
            if (input.Report == null)
            {
                return;
            }

            // 1.3.2 F10: no hospital at all: the first one, whether or not any home is at risk. It replaces the hospital
            // steps of the causes below (no second hospital action).
            bool noHospital = !HasHospital(input.Report);
            if (noHospital)
            {
                Add(list, new TextRef(CoachKeys.DoFirstHospital), null, CostOf(input.Cards, Category.Health));
            }

            if (input.Report.Health == null)
            {
                return;
            }

            foreach (CausePoints cause in input.Report.Health.Causes.Take(2))
            {
                TextRef effect = HealthEffect(cause.Points);
                switch (cause.Cause)
                {
                    case HealthCause.NoHospital:
                    case HealthCause.LongTrip:
                        if (!noHospital)
                        {
                            HospitalAction(list, input, effect);
                        }
                        break;
                    case HealthCause.WeakHospital:
                        HospitalFunding funding = HospitalFunding.Of(input.Report);
                        Add(list, new TextRef(CoachKeys.DoHospitalFund),
                            funding != null ? HealthEffect(Math.Min(cause.Points, funding.HealthPoints)) : effect,
                            funding != null ? new CoachCost(CoachCostKind.Monthly, funding.Monthly) : NoCost);
                        break;
                    case HealthCause.LowNature:
                        Add(list, new TextRef(CoachKeys.DoNature), effect, new CoachCost(CoachCostKind.Props));
                        break;
                    default:
                        Add(list, new TextRef(CoachKeys.DoPollution), effect, NoCost);
                        break;
                }
            }
        }

        /// <summary>The weakest parts of a pulse indicator, as things to do. A part with no known action is skipped.</summary>
        private static void PulseActions(List<CoachAction> list, CoachInputs input, int variable, int count)
        {
            if (input.Pulse == null || !input.Pulse.ValuesReady)
            {
                return;   // B10: no actions from the zeros of a loading city
            }
            PulseIndicator indicator = input.Pulse?.Indicators.FirstOrDefault(i => i.Variable == variable);
            if (indicator == null)
            {
                return;
            }

            // 1.3.2 F7: a part at 90 or more is good enough; nothing to do for it.
            // 1.4.2 T2: only the lowest part says "the weakest part"; the steps are sorted by cost later, so the order does not say it.
            float lowest = indicator.Parts.Count > 0 ? indicator.Parts.Min(p => p.Value) : 0f;
            foreach (PulsePart part in indicator.Parts.Where(p => p.Value < PulseCatalog.GoodEnough).Take(count))
            {
                string key = part.Value <= lowest ? CoachKeys.EffectPart : CoachKeys.EffectPartScore;
                TextRef effect = new(key, new GameTextRef(part.Key), Rounding.Whole(part.Value));
                switch (part.Key)
                {
                    case "nat":
                    case "environ":
                        Add(list, new TextRef(CoachKeys.DoNature), effect, new CoachCost(CoachCostKind.Props));
                        break;
                    case "healthlvl":
                    case "hospcomm":
                        HospitalAction(list, input, effect);
                        break;
                    case "rby":
                        // 1.3.2 F4: no shop the game has no demand for. 1.4.2 S1: not "zone shops" when basic retail is over-built.
                        TextRef shops = ShopsStep(input);
                        if (shops != null)
                        {
                            Add(list, shops, effect, FreeCost);
                        }
                        break;
                    case "cspeed":
                    case "trafficflow":
                        Add(list, new TextRef(CoachKeys.DoTraffic), effect, NoCost);
                        break;
                    case "pow":
                        UtilityAction(list, input, Category.Energy, effect);
                        break;
                    case "wat":
                        UtilityAction(list, input, Category.Water, effect);
                        break;
                    case "sanit":
                        UtilityAction(list, input, Category.Waste, effect);
                        break;
                    case "sec":
                        Add(list, new TextRef(CoachKeys.DoCrimeCard), effect,
                            CostOf(input.Cards?.Where(a => !ServicesAdvisor.IsFireCard(a)).ToList(), Category.Security));   // 1.7.1: a fire station lowers no crime
                        break;
                    case "labsup":
                    case "wrkp":
                        // 1.3.2 F4: more homes do not help without residential demand or when unemployment is high.
                        if (!HomesForJobsNotNeeded(input.Economy))
                        {
                            Add(list, new TextRef(CoachKeys.DoHomesForJobs), effect, FreeCost);
                        }
                        break;
                    case "txbonus":
                        BusinessTaxAction(list, input, effect);
                        break;
                    case "airpollu":
                    case "noipollu":
                        Add(list, new TextRef(CoachKeys.DoPollution), effect, NoCost);
                        break;
                }
            }
        }

        /// <summary>
        /// 1.4.2 S1: the step for a weak "Retail Nearby". The plan said "zone shops near homes" while the city card said "too much
        /// built: basic retail". Basic retail with demand: zone shops. Over-built basic retail and people who want homes: zone the
        /// homes next to the shops there are (that raises Retail Nearby too). Else advanced shops when they have demand. Else nothing.
        /// Without the game's demand: zone shops, as before.
        /// </summary>
        public static TextRef ShopsStep(CoachInputs input)
        {
            DemandSnapshot demand = input.Report?.Overview?.Demand;
            DemandLine basic = demand?.Of(TaxClass.BasicRetail);
            DemandLine advanced = demand?.Of(TaxClass.AdvancedRetail);
            if (basic == null || advanced == null || basic.Demand > 0f)
            {
                return new TextRef(CoachKeys.DoShops);
            }
            if (input.Economy != null && input.Economy.ResidentialDemand > 0f)
            {
                return new TextRef(CoachKeys.DoHomesNearShops);
            }
            return advanced.Demand > 0f ? new TextRef(CoachKeys.DoShopsAdvanced) : null;
        }

        /// <summary>1.3.2 F4: both retail classes have demand 0 or less. False when the game's demand is not read.</summary>
        public static bool NoRetailDemand(CoachInputs input)
        {
            DemandSnapshot demand = input.Report?.Overview?.Demand;
            DemandLine basic = demand?.Of(TaxClass.BasicRetail);
            DemandLine advanced = demand?.Of(TaxClass.AdvancedRetail);
            return basic != null && advanced != null && basic.Demand <= 0f && advanced.Demand <= 0f;
        }

        /// <summary>1.4.0 R8: businesses ask for land for jobs while unemployment is from 8 %: jobs limit the growth. False without economy data.</summary>
        public static bool JobsLimitGrowth(CityEconomy e) => e != null && e.UnemploymentKnown && e.Unemployment >= JobsFirstRate && e.JobDemand >= MinJobDemand;

        /// <summary>The unemployment (percent) from which the game's growth slows (the "jobs|growth" card starts here too).</summary>
        public const float JobsFirstRate = 8f;

        /// <summary>The business demand below which zoning for jobs is not worth a step (as the unemployment card: 10 jobs).</summary>
        public const float MinJobDemand = 10f;

        /// <summary>1.3.2 F4: no residential demand, or unemployment of 8 % or more. False without economy data.</summary>
        public static bool HomesForJobsNotNeeded(CityEconomy e) => e != null && (e.ResidentialDemand <= 0f || e.Unemployment >= 8f);

        /// <summary>1.3.2 F10: a built hospital in the city.</summary>
        public static bool HasHospital(CityReport report) =>
            report?.Buildings != null && report.Buildings.Any(b => b.Snapshot.Service == CoverageService.Hospital && b.Snapshot.IsBuilt);

        /// <summary>
        /// 1.3.0: a hospital step only for homes at risk. When the health card starts with another step (switch on, funding),
        /// the step says "follow the health card", with the cost of that step.
        /// </summary>
        private static void HospitalAction(List<CoachAction> list, CoachInputs input, TextRef effect)
        {
            if (input.Report?.Health == null || input.Report.Health.Homes.Count == 0)
            {
                return;
            }
            Advice card = input.Cards?.FirstOrDefault(a => a.Category == Category.Health && !a.AnyCategory && (a.FirstMonthly.HasValue || a.Spend != null));
            Add(list, new TextRef(card?.FirstMonthly.HasValue == true ? CoachKeys.DoHealthCard : CoachKeys.DoHospital), effect, CostOf(input.Cards, Category.Health));
        }

        private static void UtilityAction(List<CoachAction> list, CoachInputs input, Category category, TextRef effect)
        {
            Add(list, new TextRef(CoachKeys.DoUtility, new TextRef(ProblemKeys.CategoryName(category))), effect, CostOf(input.Cards, category));
        }

        /// <summary>Business tax bonus: lower the business class with the highest rate by 1 point.</summary>
        private static void BusinessTaxAction(List<CoachAction> list, CoachInputs input, TextRef effect)
        {
            TaxLine top = input.Finance?.Taxes
                .Where(t => t.Class >= TaxClass.BasicRetail && t.Rate > 0f)
                .OrderByDescending(t => t.Rate)
                .FirstOrDefault();
            if (top == null)
            {
                return;
            }

            int jobs = JobsPerPoint(input.Economy, top);
            if (jobs > 0)
            {
                effect = new TextRef(effect.Key == CoachKeys.EffectPart ? CoachKeys.EffectPartJobs : CoachKeys.EffectPartScoreJobs, effect.Args[0], effect.Args[1], jobs);
            }
            Add(list, new TextRef(CoachKeys.DoTaxOne, new TextRef(BusinessClassKey(top.Class))), effect,
                new CoachCost(CoachCostKind.TaxesPerPoint, top.Income / top.Rate));
        }

        /// <summary>Jobs that a point less of a business tax gives (the same rule as the unemployment card). 0 when unknown.</summary>
        private static int JobsPerPoint(CityEconomy e, TaxLine tax)
        {
            return e == null ? 0 : Rounding.Whole(AlertMath.JobsPerTaxPoint(DemandMath.SectorOf(tax.Class), tax.RateWithLand ?? tax.Rate,
                e.Low?.Residents ?? 0, e.Middle?.Residents ?? 0, e.High?.Residents ?? 0, tax.GameInvestment));
        }

        private static string BusinessClassKey(TaxClass c)
        {
            return c switch
            {
                TaxClass.BasicRetail => TextKeys.CityTaxBasicRetail,
                TaxClass.AdvancedRetail => TextKeys.CityTaxAdvancedRetail,
                TaxClass.BasicOffice => TextKeys.CityTaxBasicOffice,
                TaxClass.AdvancedOffice => TextKeys.CityTaxAdvancedOffice,
                TaxClass.BasicIndustry => TextKeys.CityTaxBasicIndustry,
                _ => TextKeys.CityTaxAdvancedIndustry,
            };
        }

        /// <summary>"Up to +4 health points": the singular text for 1 point.</summary>
        private static TextRef HealthEffect(int points) => new(HealthKeys.Counted(CoachKeys.EffectHealth, points), points);

        /// <summary>The cost of an action as a text, or null when it has none to show ("Free" is a text).</summary>
        public static TextRef CostText(CoachCost cost)
        {
            return cost.Kind switch
            {
                CoachCostKind.Free => new TextRef(CoachKeys.CostFree),
                CoachCostKind.Monthly => new TextRef(CoachKeys.CostMonthly, new MoneyArg((float)cost.Amount)),
                CoachCostKind.Once => new TextRef(CoachKeys.CostOnce, new MoneyArg((float)cost.Amount), new MoneyArg((float)cost.Monthly)),
                CoachCostKind.Taxes => new TextRef(CoachKeys.CostTaxes, new MoneyArg((float)cost.Amount)),
                CoachCostKind.TaxesPerPoint => new TextRef(CoachKeys.CostTaxesPerPoint, new MoneyArg((float)cost.Amount)),
                CoachCostKind.MonthlyPerPoint => new TextRef(CoachKeys.CostMonthlyPerPoint, new MoneyArg((float)cost.Amount)),
                CoachCostKind.Props => new TextRef(CoachKeys.CostProps),
                _ => null,
            };
        }
    }
}
