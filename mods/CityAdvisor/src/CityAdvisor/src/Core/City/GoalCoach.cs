using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>One step of a goal plan: a text key and its arguments (numbers, MoneyArg, GameTextRef, TextRef, building lists).</summary>
    public sealed record CoachStep(string Key, IReadOnlyList<object> Args);

    /// <summary>What the plans read: the finances, the economy, the pulse and the report of the last scan. Each can be null.</summary>
    public sealed record CoachInputs(FinanceSnapshot Finance, CityEconomy Economy, PulseSnapshot Pulse, CityReport Report, IReadOnlyList<Advice> Cards = null,
    IReadOnlyList<HomeWealthInput> Homes = null)
    {
        /// <summary>
        /// 1.6.0 §2.3: false when the self-test of the game's wealth rules failed (HomeWealth.RangesMatch and the formula). The class
        /// goals then have no plan and no actions: their 41 and 71 points may no longer be the game's.
        /// </summary>
        public bool WealthRules { get; init; } = true;
    }

    /// <summary>
    /// The plan of a goal of the next star, from the numbers of the city now: at most <see cref="MaxSteps"/> steps, each a
    /// number the player can act on. A step without its data is skipped. A met goal has no plan. Pure logic.
    /// The wealth formula is the game's (LotUtils.GetResidentialIncomeData): wealth = income × 0.7 + rent and land value +
    /// productivity × (tax score − 60) / 100 × 0.7 − commute penalty, with income = productivity × 0.6 − health cost
    /// and tax score = 100 × (1 − (rate × 0.6 + work rate × 0.4) / 45) (LotUtils: the home's own rate weighs 0.6).
    /// </summary>
    public static partial class GoalCoach
    {
        public const int MaxSteps = 6;

        /// <summary>1.5.0 P1: the middle-class goal has the homes at risk, the city's heading and the summary as well.</summary>
        public const int MaxMiddleSteps = 8;

        private const float MiddleWealth = 41f;     // Wealth from which a low-income home moves up (the game: potential 1 from 41.0)
        private const float UpperWealth = 71f;      // The same for a middle-income home (from 71.0)
        private const float GoodTaxScore = 60f;     // At this tax score the tax neither adds nor takes wealth

        public static IReadOnlyList<CoachStep> Plan(MilestoneGoalView goal, CoachInputs input)
        {
            if (goal == null || goal.Met || input == null || goal.LabelKey == null)
            {
                return Array.Empty<CoachStep>();
            }

            if (input.Report?.Overview?.Settling == true)
            {
                // 1.4.0 R2: just after a load the nature, environment and land value still come from empty maps.
                return new[] { Step(CoachKeys.Settling) };
            }

            if (!input.WealthRules && IsClassGoal(goal))
            {
                return Array.Empty<CoachStep>();
            }

            List<CoachStep> steps;
            switch (goal.LabelKey)
            {
                case "ms_taxes10":
                    steps = Taxes(goal, input);
                    break;
                case "ms_middle":
                    steps = MiddleClass(goal, input);
                    break;
                case "ms_upper5":
                case "ms_upper20":
                    steps = Class(input.Economy?.Middle, UpperWealth, input.Finance);
                    break;
                case "ms_education60":
                case "ms_education90":
                    steps = Education(input, goal);
                    break;
                case "ms_schools":
                    steps = Schools(input);
                    break;
                case "ms_debt":
                    steps = Debt(goal, input);
                    break;
                case "ms_health50":
                    steps = Health(input);
                    break;
                case "ms_qol70":
                case "ms_qol90":
                case "ms_rank":
                    steps = Pulse(input, 14, 3);
                    break;
                case "ms_traffic":
                case "ms_utilities":
                    steps = Pulse(input, 26, 3);
                    break;
                case "ms_unemployment":
                    steps = Pulse(input, 33, 3);
                    if (input.Economy != null)
                    {
                        // B8: while the game warms up its unemployment is 0, not a value: say so, and plan nothing on it.
                        steps.Add(!input.Economy.UnemploymentKnown ? Step(CoachKeys.JobsNoData)
                            : input.Economy.JobDemand < 1f ? NoJobs(input)
                            : Step(CoachKeys.Jobs, Round1(input.Economy.Unemployment), Rounding.Whole(input.Economy.JobDemand)));
                    }
                    break;
                default:
                    steps = goal.LabelKey.StartsWith("ms_pop", StringComparison.Ordinal) ? Population(input) : new List<CoachStep>();
                    break;
            }
            return steps.Take(goal.LabelKey == "ms_middle" ? MaxMiddleSteps : MaxSteps).ToList();
        }

        /// <summary>The goals whose plan uses the class limits (41 and 71 points of wealth).</summary>
        private static bool IsClassGoal(MilestoneGoalView goal) => goal.LabelKey is "ms_middle" or "ms_upper5" or "ms_upper20";

        /// <summary>
        /// The middle-class goal (1.5.0 P1): the middle-income homes at risk first, then the steps of the low-income homes,
        /// where the city is heading and the share with all the steps.
        /// </summary>
        private static List<CoachStep> MiddleClass(MilestoneGoalView goal, CoachInputs input)
        {
            List<CoachStep> steps = Class(input.Economy?.Low, MiddleWealth, input.Finance);
            if (steps.Count == 0)
            {
                return steps;
            }

            if (MiddleAtRisk(input.Cards))
            {
                steps.Insert(0, Step(CoachKeys.ClassProtectMiddle));
            }

            float? heading = MiddleGoal.Heading(input.Report?.Overview?.Classes);
            if (heading.HasValue)
            {
                steps.Add(Step(CoachKeys.ClassHeading, Round1(heading.Value)));
            }

            // The steps are the brakes of the low-income homes (Brakes): their wealth, added together, is the change with all of them.
            float total = Brakes(input.Economy.Low).Sum(b => b.Points);
            float? all = MiddleGoal.AllStepsPercent(input.Homes, total);
            if (all.HasValue)
            {
                float target = goal.Target;
                steps.Add(all.Value >= target
                    ? Step(CoachKeys.ClassAllSteps, Rounding.Whole(all.Value), Rounding.Whole(target))
                    : Step(CoachKeys.ClassAllStepsShort, Rounding.Whole(all.Value), Rounding.Whole(target), Rounding.Whole(target - all.Value)));
            }
            return steps;
        }

        /// <summary>True when the card "middle-income homes at risk of abandonment" is on (ClassOutlookAdvisor).</summary>
        public static bool MiddleAtRisk(IReadOnlyList<Advice> cards)
        {
            return cards != null && cards.Any(c => c.Id == ClassOutlookAdvisor.IdPrefix + HomeClass.Middle
                && c.TitleKey == WealthKeys.ClassCardTitleAbandon);
        }


        private static CoachStep Step(string key, params object[] args) => new(key, args);

        /// <summary>A step with a count of points: the singular text for 1 point.</summary>
        private static CoachStep PointStep(string key, int points, params object[] args) => new(HealthKeys.Counted(key, points), args);

        /// <summary>The businesses want no more room: lower the dearest business tax, with its jobs and its cost when they are known.</summary>
        private static CoachStep NoJobs(CoachInputs input)
        {
            float unemployment = Round1(input.Economy.Unemployment);
            TaxLine top = input.Finance?.Taxes.Where(t => t.Class >= TaxClass.BasicRetail && t.Rate > 0f).OrderByDescending(t => t.Rate).FirstOrDefault();
            int jobs = top == null ? 0 : JobsPerPoint(input.Economy, top);
            return jobs > 0
                ? Step(CoachKeys.JobsNoneTax, unemployment, new TextRef(BusinessClassKey(top.Class)), jobs, new MoneyArg(top.Income / top.Rate))
                : Step(CoachKeys.JobsNone, unemployment);
        }

        private static float Round1(float value) => (float)Math.Round(value, 1);

        // ---- Residential taxes at the goal ----

        private static List<CoachStep> Taxes(MilestoneGoalView goal, CoachInputs input)
        {
            List<CoachStep> steps = new();
            FinanceSnapshot f = input.Finance;
            if (f == null)
            {
                return steps;
            }

            List<TaxLine> over = f.Taxes
                .Where(t => t.Class is TaxClass.LowIncome or TaxClass.MiddleIncome or TaxClass.HighIncome && t.Rate > goal.Target && t.Rate > 0f)
                .ToList();
            if (over.Count == 0)
            {
                return steps;
            }

            // The income of a class is in proportion to its rate (GetTaxPaid): one point of rate is income / rate.
            float perPoint = over.Sum(t => t.Income / t.Rate);
            float loss = over.Sum(t => t.Income * (t.Rate - goal.Target) / t.Rate);
            float flow = (float)f.MonthlyCashFlow;
            steps.Add(Step(CoachKeys.TaxCost, new MoneyArg(loss), new MoneyArg(flow - loss)));

            if (flow - loss < 0f)
            {
                // How long the cash and the automatic loan last with that balance.
                int months = (int)Math.Floor(Math.Max(0.0, f.Balance + FinanceMath.Room(f)) / -(flow - loss));
                steps.Add(Step(MonthKeys.Of(CoachKeys.TaxMonths, months), months));
            }

            if (flow > 0f && perPoint > 0f)
            {
                int points = (int)Math.Floor(flow / perPoint);
                if (points >= 1)
                {
                    steps.Add(PointStep(CoachKeys.TaxPoints, points, points, new MoneyArg(perPoint)));
                }
            }

            if (flow - loss < 0f)
            {
                float oversized = OversizedCost(input.Report);
                if (oversized > 0f)
                {
                    steps.Add(Step(CoachKeys.TaxSources, new MoneyArg(oversized)));
                }
                if (f.DebtRepaymentRate >= 1)
                {
                    // The game allows a payment rate from 0 to 100 %. At 0 the payment stays, the debt does not go down.
                    steps.Add(Step(CoachKeys.TaxDebtPay, new MoneyArg((float)f.DebtPayment), f.DebtRepaymentRate, new MoneyArg((float)f.DebtInterest)));
                }
            }

            ClassStats low = input.Economy?.Low;
            if (low != null)
            {
                // Each point of residential rate is 0.6 × 100 / 45 points of tax score (the work place's rate weighs the
                // other 0.4); the tax term of the wealth is productivity × score / 100 × 0.7. So about 0.93 × productivity / 100.
                steps.Add(Step(CoachKeys.TaxWealth, Round1(MoneyPlans.WealthPerTaxPoint(low.AvgProductivity))));
            }
            return steps;
        }

        /// <summary>Monthly cost of the buildings the game marks "Expenses": money that goes to buildings much larger than their users. 1.8.0: without the fire stations, whose budget is not a saving.</summary>
        private static float OversizedCost(CityReport report)
        {
            if (report == null)
            {
                return 0f;
            }

            IEnumerable<BuildingReport> network = report.Problems
                .Where(g => g.Problem == ProblemId.NetworkExpenses)
                .SelectMany(g => g.Buildings);
            return report.Buildings
                .Where(IsOversizedToCut)
                .Concat(network)
                .GroupBy(b => b.Snapshot.LotIndex)
                .Sum(g => g.First().Snapshot.MonthlyCost);
        }

        /// <summary>What 10 points less budget saves each month in the oversized buildings that have a budget of their own.</summary>
        private static float OversizedSaving(CityReport report)
        {
            return report == null ? 0f
                : report.Buildings.Where(IsOversizedToCut).Sum(b => CostInsight.TenPointSaving(b.Snapshot));
        }

        private static bool IsOversizedToCut(BuildingReport b) => b.Diagnosis.Problem == ProblemId.Expenses && !ServiceKinds.IsFire(b.Snapshot);

        // ---- Middle and high income classes ----

        private static List<CoachStep> Class(ClassStats s, float wealthNeeded, FinanceSnapshot finance)
        {
            List<CoachStep> steps = new();
            if (s == null || s.Lots <= 0)
            {
                return steps;
            }

            steps.Add(Step(s.ReadyToUpgrade == 1 ? CoachKeys.ClassReadyOne : CoachKeys.ClassReady, s.ReadyToUpgrade, Rounding.Whole(s.AvgWealth), Rounding.Whole(wealthNeeded)));
            steps.AddRange(Brakes(s).Select(b => b.Step));
            if (wealthNeeded == UpperWealth)
            {
                // The upper class comes only from the middle class, so the tax of the middle-income class is the one that counts.
                TaxLine middle = finance?.Taxes.FirstOrDefault(t => t.Class == TaxClass.MiddleIncome);
                steps.Add(middle != null && middle.Rate > UpperClassTax && middle.Income > 0f
                    ? Step(CoachKeys.ClassUpperTaxCost, Rounding.Whole(middle.Rate), new MoneyArg(middle.Income * (middle.Rate - UpperClassTax) / middle.Rate),
                        new MoneyArg(middle.Income))
                    : Step(CoachKeys.ClassUpperTax));
            }
            return steps;
        }

        /// <summary>The middle-income rate that the upper-class text names.</summary>
        private const float UpperClassTax = 5f;

        private enum Brake { Productivity, Health, Commute, Housing, Tax }

        /// <summary>
        /// The brakes of a class, in points of wealth from the game's formula. The three largest, from the largest.
        /// </summary>
        private static List<(float Points, Brake Kind, CoachStep Step)> Brakes(ClassStats s)
        {
            List<(float Points, Brake Kind, CoachStep Step)> brakes = new()
            {
                ((100f - s.AvgProductivity) * 0.42f, Brake.Productivity, Step(CoachKeys.ClassProductivity, Rounding.Whole(s.AvgProductivity))),
                (0.7f * s.AvgHealthcareCost, Brake.Health, PointStep(CoachKeys.ClassHealth, Rounding.Whole(0.7f * s.AvgHealthcareCost), Rounding.Whole(0.7f * s.AvgHealthcareCost))),
                (s.AvgCommutePenalty, Brake.Commute, PointStep(CoachKeys.ClassCommute, Rounding.Whole(s.AvgCommutePenalty), Rounding.Whole(s.ShareCommuteOver400), Rounding.Whole(s.AvgCommutePenalty))),
            };
            if (s.AvgPropertyRent is float rent)
            {
                // The rent takes 0.3 of the room below 100 (the spec of P7.2). Not shown when the rent was not read.
                float housingPoints = 0.3f * (100f - rent);
                // The cause is the cost with less affordability: the land or the building.
                bool land = (s.AvgLandAffordable ?? 0f) <= (s.AvgBuildingAffordable ?? 0f);
                brakes.Add((housingPoints, Brake.Housing, PointStep(CoachKeys.ClassHousing, Rounding.Whole(housingPoints), Rounding.Whole(housingPoints),
                    new TextRef(land ? CoachKeys.ClassHousingLand : CoachKeys.ClassHousingBuilding))));
            }

            if (s.AvgTaxScore < GoodTaxScore)
            {
                float taxPoints = s.AvgProductivity / 100f * 0.7f * (GoodTaxScore - s.AvgTaxScore);
                brakes.Add((taxPoints, Brake.Tax, PointStep(CoachKeys.ClassTax, Rounding.Whole(taxPoints), Rounding.Whole(taxPoints))));
            }

            return brakes.Where(b => b.Points >= 0.5f).OrderByDescending(b => b.Points).Take(3).ToList();
        }

        // ---- Education and schools ----

        private static List<CoachStep> Education(CoachInputs input, MilestoneGoalView goal)
        {
            List<CoachStep> steps = new();
            CityEconomy e = input.Economy;
            if (e == null)
            {
                return steps;
            }

            List<BuildingReport> full = ReportsOf(input.Report, e.Schools.Where(s => s.Usage > 1f).Select(s => s.Lot));
            if (full.Count > 0)
            {
                steps.Add(Step(CoachKeys.EduFull, full));
            }

            // 1.3.2 F1: a missing level first, then the high school; the university only for the 90 goal with a high school.
            if (!e.HasElementary)
            {
                steps.Add(Step(CoachKeys.EduElementary));
            }
            else if (!e.HasHighSchool)
            {
                steps.Add(Step(CoachKeys.EduHighSchool));
            }
            if (e.HasHighSchool && e.NoUniversityShare > 20f && goal.LabelKey == "ms_education90")
            {
                steps.Add(Step(CoachKeys.EduUniversity, Rounding.Whole(e.NoUniversityShare)));
            }

            SchoolStats weakest = e.Schools.OrderBy(s => s.Quality).FirstOrDefault();
            List<BuildingReport> weakestReport = weakest == null ? new List<BuildingReport>() : ReportsOf(input.Report, new[] { weakest.Lot });
            if (weakest != null && weakestReport.Count > 0)
            {
                steps.Add(Step(CoachKeys.EduQuality, weakestReport, Rounding.Whole(weakest.Quality)));
            }
            steps.Add(Step(CoachKeys.EduSlow));
            return steps;
        }

        private static List<CoachStep> Schools(CoachInputs input)
        {
            List<CoachStep> steps = new();
            CityEconomy e = input.Economy;
            if (e == null)
            {
                return steps;
            }

            List<SchoolStats> low = e.Schools.Where(s => s.SocioEconomic < 40f).ToList();
            List<BuildingReport> reports = ReportsOf(input.Report, low.Select(s => s.Lot));
            if (low.Count > 0 && reports.Count > 0)
            {
                steps.Add(Step(CoachKeys.SchoolsMix, reports, Rounding.Whole(low.Min(s => s.SocioEconomic))));
            }
            return steps;
        }

        private static List<BuildingReport> ReportsOf(CityReport report, IEnumerable<int> lots)
        {
            if (report == null)
            {
                return new List<BuildingReport>();
            }

            HashSet<int> wanted = new(lots);
            return report.Buildings.Where(b => wanted.Contains(b.Snapshot.LotIndex)).ToList();
        }

        // ---- Debt, health and the pulse ----

        private static List<CoachStep> Debt(MilestoneGoalView goal, CoachInputs input)
        {
            List<CoachStep> steps = new();
            FinanceSnapshot f = input.Finance;
            double? ratio = f?.DebtToGdp;
            if (f == null || !ratio.HasValue || ratio.Value <= goal.Target)
            {
                return steps;
            }

            int rate = f.DebtRepaymentRate;
            if (rate > 0 && rate < 100 && f.DebtTotal > 0 && f.ModeledGdp > 0)
            {
                double months = Math.Log(goal.Target / 100.0 * f.ModeledGdp / f.DebtTotal) / Math.Log(1.0 - (rate / 100.0));
                int whole = Math.Max(1, (int)Math.Ceiling(months));
                steps.Add(Step(MonthKeys.Of(CoachKeys.DebtMonths, whole), whole, rate));
            }
            DebtRateChange raise = MoneyPlans.RaiseDebtRate(f);
            if (raise != null)
            {
                steps.Add(Step(CoachKeys.DebtRate, raise.From, raise.To, new MoneyArg((float)raise.Monthly)));
            }
            return steps;
        }

        private static List<CoachStep> Health(CoachInputs input)
        {
            List<CoachStep> steps = new();
            if (input.Report == null)
            {
                return steps;
            }

            // 1.3.2 F10: no hospital at all: the step comes first, whether or not any home is at risk.
            if (!HasHospital(input.Report))
            {
                steps.Add(Step(CoachKeys.HealthNoHospital));
            }
            if (input.Report.Health == null)
            {
                return steps;
            }

            foreach (CausePoints cause in input.Report.Health.Causes.Take(2))
            {
                steps.Add(PointStep(CoachKeys.HealthCause, cause.Points, new TextRef(HealthKeys.Part(cause.Cause), cause.Points)));   // 2.7.0 CA-3: the part has its own number
            }
            return steps;
        }

        /// <summary>The weakest parts of a pulse indicator, as steps.</summary>
        private static List<CoachStep> Pulse(CoachInputs input, int variable, int count)
        {
            List<CoachStep> steps = new();
            if (input.Pulse == null || !input.Pulse.ValuesReady)
            {
                return steps;   // B10: no advice from the zeros of a loading city
            }
            PulseIndicator indicator = input.Pulse?.Indicators.FirstOrDefault(i => i.Variable == variable);
            if (indicator == null)
            {
                return steps;
            }

            // 1.3.2 F7: a part at 90 or more is good enough; it is not a step.
            foreach (PulsePart part in indicator.Parts.Where(p => p.Value < PulseCatalog.GoodEnough).Take(count))
            {
                steps.Add(Step(CoachKeys.Part, new GameTextRef(part.Key), Rounding.Whole(part.Value)));
            }
            return steps;
        }

        private static List<CoachStep> Population(CoachInputs input)
        {
            List<CoachStep> steps = Pulse(input, 14, 3);
            if (JobsLimitGrowth(input.Economy))
            {
                // 1.4.0 R8: the jobs come first in the reasons too.
                steps.Insert(0, Step(CoachKeys.Jobs, Round1(input.Economy.Unemployment), Rounding.Whole(input.Economy.JobDemand)));
            }
            if (input.Economy != null)
            {
                steps.Add(input.Economy.ResidentialDemand < 1f
                    ? Step(CoachKeys.PopNone)
                    : Step(CoachKeys.Pop, Rounding.Whole(input.Economy.ResidentialDemand)));
            }
            return steps;
        }
    }
}
