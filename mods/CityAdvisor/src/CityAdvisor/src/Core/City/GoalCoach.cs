using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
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
    public sealed record CoachInputs(FinanceSnapshot Finance, CityEconomy Economy, PulseSnapshot Pulse, CityReport Report, IReadOnlyList<Advice> Cards = null);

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

        private const float MiddleWealth = 40f;     // Wealth from which a low-income home moves up
        private const float UpperWealth = 70f;      // The same for a middle-income home
        private const float GoodTaxScore = 60f;     // At this tax score the tax neither adds nor takes wealth

        public static IReadOnlyList<CoachStep> Plan(MilestoneGoalView goal, CoachInputs input)
        {
            if (goal == null || goal.Met || input == null || goal.LabelKey == null)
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
                    steps = Class(input.Economy?.Low, MiddleWealth);
                    break;
                case "ms_upper5":
                case "ms_upper20":
                    steps = Class(input.Economy?.Middle, UpperWealth);
                    break;
                case "ms_education60":
                case "ms_education90":
                    steps = Education(input);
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
                        steps.Add(input.Economy.JobDemand < 1f
                            ? Step(CoachKeys.JobsNone, Round1(input.Economy.Unemployment))
                            : Step(CoachKeys.Jobs, Round1(input.Economy.Unemployment), Rounding.Whole(input.Economy.JobDemand)));
                    }
                    break;
                default:
                    steps = goal.LabelKey.StartsWith("ms_pop", StringComparison.Ordinal) ? Population(input) : new List<CoachStep>();
                    break;
            }
            return steps.Take(MaxSteps).ToList();
        }

        private static CoachStep Step(string key, params object[] args) => new(key, args);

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
                steps.Add(Step(CoachKeys.TaxMonths, months));
            }

            if (flow > 0f && perPoint > 0f)
            {
                int points = (int)Math.Floor(flow / perPoint);
                if (points >= 1)
                {
                    steps.Add(Step(CoachKeys.TaxPoints, points, new MoneyArg(perPoint)));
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
                steps.Add(Step(CoachKeys.TaxWealth, Round1(0.7f * (0.6f * 100f / 45f) * low.AvgProductivity / 100f)));
            }
            return steps;
        }

        /// <summary>Monthly cost of the buildings the game marks "Expenses": money that goes to buildings much larger than their users.</summary>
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
                .Where(b => b.Diagnosis.Problem == ProblemId.Expenses)
                .Concat(network)
                .GroupBy(b => b.Snapshot.LotIndex)
                .Sum(g => g.First().Snapshot.MonthlyCost);
        }

        // ---- Middle and high income classes ----

        private static List<CoachStep> Class(ClassStats s, float wealthNeeded)
        {
            List<CoachStep> steps = new();
            if (s == null || s.Lots <= 0)
            {
                return steps;
            }

            steps.Add(Step(s.ReadyToUpgrade == 1 ? CoachKeys.ClassReadyOne : CoachKeys.ClassReady, s.ReadyToUpgrade, Rounding.Whole(s.AvgWealth), Rounding.Whole(wealthNeeded)));
            steps.AddRange(Brakes(s).Select(b => b.Step));
            return steps;
        }

        private enum Brake { Productivity, Health, Commute, Tax }

        /// <summary>
        /// The brakes of a class, in points of wealth from the game's formula. The three largest, from the largest.
        /// </summary>
        private static List<(float Points, Brake Kind, CoachStep Step)> Brakes(ClassStats s)
        {
            List<(float Points, Brake Kind, CoachStep Step)> brakes = new()
            {
                ((100f - s.AvgProductivity) * 0.42f, Brake.Productivity, Step(CoachKeys.ClassProductivity, Rounding.Whole(s.AvgProductivity))),
                (0.7f * s.AvgHealthcareCost, Brake.Health, Step(CoachKeys.ClassHealth, Rounding.Whole(0.7f * s.AvgHealthcareCost))),
                (s.AvgCommutePenalty, Brake.Commute, Step(CoachKeys.ClassCommute, Rounding.Whole(s.ShareCommuteOver400), Rounding.Whole(s.AvgCommutePenalty))),
            };
            if (s.AvgTaxScore < GoodTaxScore)
            {
                float taxPoints = s.AvgProductivity / 100f * 0.7f * (GoodTaxScore - s.AvgTaxScore);
                brakes.Add((taxPoints, Brake.Tax, Step(CoachKeys.ClassTax, Rounding.Whole(taxPoints))));
            }

            return brakes.Where(b => b.Points >= 0.5f).OrderByDescending(b => b.Points).Take(3).ToList();
        }

        // ---- Education and schools ----

        private static List<CoachStep> Education(CoachInputs input)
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
            if (e.NoUniversityShare > 20f)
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
                steps.Add(Step(CoachKeys.DebtMonths, Math.Max(1, (int)Math.Ceiling(months)), rate));
            }
            if (f.DebtTotal / 100.0 < f.MonthlyCashFlow)
            {
                steps.Add(Step(CoachKeys.DebtRate));
            }
            return steps;
        }

        private static List<CoachStep> Health(CoachInputs input)
        {
            List<CoachStep> steps = new();
            if (input.Report?.Health == null)
            {
                return steps;
            }

            foreach (CausePoints cause in input.Report.Health.Causes.Take(2))
            {
                steps.Add(Step(CoachKeys.HealthCause, new TextRef(HealthKeys.Part(cause.Cause)), cause.Points));
            }
            return steps;
        }

        /// <summary>The weakest parts of a pulse indicator, as steps.</summary>
        private static List<CoachStep> Pulse(CoachInputs input, int variable, int count)
        {
            List<CoachStep> steps = new();
            PulseIndicator indicator = input.Pulse?.Indicators.FirstOrDefault(i => i.Variable == variable);
            if (indicator == null)
            {
                return steps;
            }

            foreach (PulsePart part in indicator.Parts.Take(count))
            {
                steps.Add(Step(CoachKeys.Part, new GameTextRef(part.Key), Rounding.Whole(part.Value)));
            }
            return steps;
        }

        private static List<CoachStep> Population(CoachInputs input)
        {
            List<CoachStep> steps = Pulse(input, 14, 3);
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
