using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0: every piece of advice about a tax or a budget says how much and what it gives.</summary>
    public class V130MoneyAdviceTests
    {
        // Two taxes: 10 % gives 10,000 and 20 % gives 40,000. One point of each: 1,000 + 2,000 = 3,000 a month.
        private static readonly TaxLine[] Taxes = { new(TaxClass.MiddleIncome, 10f, 10000f), new(TaxClass.BasicRetail, 20f, 40000f) };

        private static TextFormatter Formatter(string language)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return f;
        }

        private static AdviceTexts Texts(string language = "English")
        {
            TextFormatter f = Formatter(language);
            return new AdviceTexts(f, new ProblemTexts(f, v => "$" + Rounding.Whole(v)), _ => "School", v => "$" + Rounding.Whole(v), k => k);
        }

        private static Advice Card(FinanceSnapshot f, string id)
        {
            var city = new CityState { Overview = new CityOverview { Finance = f } };
            return new FinanceAdvisor().Evaluate(new CitySnapshot(null, city, new Dictionary<CoverageService, ServiceNumbers>())).Single(a => a.Id == id);
        }

        private static MilestoneGoalView Goal(string label, float target) => new() { LabelKey = label, Target = target, AtMost = true, Met = false, Value = 99f, Unit = "%" };

        // ---------- One tax point ----------

        [Fact]
        public void OnePointOfTaxSaysTheWealthOfOnePointAndNotOfTheWholeTax()
        {
            // Productivity 60, tax score 20: the whole tax takes 0.6 x 0.7 x 40 = 16.8 points; one point of rate gives 0.56.
            var low = new ClassStats(1000, 10, 30f, 0, 60f, 0f, 0f, 20f, 0f);
            var input = new CoachInputs(new FinanceSnapshot { Taxes = new[] { new TaxLine(TaxClass.LowIncome, 10f, 5000f) } },
                new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null);

            CoachAction action = GoalCoach.Actions(Goal("ms_middle", 10f), input).Single(a => a.Do.Key == CoachKeys.DoTaxOne);

            Assert.Equal(CoachKeys.EffectWealthPerPoint, action.Effect.Key);
            Assert.Equal(0.6f, (float)action.Effect.Args[0], 3);
            Assert.Equal(500.0, action.Cost.Amount, 3);
        }

        // ---------- A city that loses money ----------

        [Fact]
        public void ALossSaysThePointsToRaiseAndTheBalanceAfter()
        {
            Advice card = Card(new FinanceSnapshot { Balance = 100000, MonthlyCashFlow = -5000, TaxRevenue = 50000, ServiceCosts = 55000, Taxes = Taxes }, "finance|negative");

            // 5,000 / 3,000 = 2 points: +6,000, so the balance is +1,000.
            Assert.Equal(TextKeys.FinanceNegativeFixTax, card.FixKey);
            Assert.StartsWith("Raise all taxes (points: 2): the balance goes to about $1000/month. Or cut $5000/month", Texts().Fix(card));
        }

        [Fact]
        public void ABigLossAsksForFivePointsAndTheRestInCosts()
        {
            Advice card = Card(new FinanceSnapshot { Balance = 100000, MonthlyCashFlow = -20000, TaxRevenue = 50000, ServiceCosts = 70000, Taxes = Taxes }, "finance|negative");

            Assert.StartsWith("Raise all taxes (points: 5): about +$15000/month. Also cut $5000/month", Texts().Fix(card));
        }

        [Theory]
        [InlineData(5, -5000, "from 5% to 2%: the balance goes to about $1000/month. The debt then falls by half in about 35 months, not 14.")]
        [InlineData(1, -1500, "from 1% to 0%: the balance goes to about $500/month. At 0% the debt does not go down, and its interest ($1000/month) stays.")]
        public void ALossOfTheDebtSaysTheNewPaymentRate(int rate, double flow, string end)
        {
            var f = new FinanceSnapshot
            {
                Balance = 100000, MonthlyCashFlow = flow, TaxRevenue = 60000, ServiceCosts = 55000, DebtTotal = 200000, DebtLimit = 1000000,
                DebtRepaymentRate = rate, DebtPayment = 2000 * rate, DebtInterest = 1000, Taxes = Taxes,
            };
            Assert.EndsWith(end, Texts().Fix(Card(f, "finance|negative")));
        }

        [Theory]
        [InlineData(-12000, -2000, "Raise all taxes (points: 1): the balance goes to about $1000/month, and the cash is positive in about 12 months.")]
        [InlineData(-12000, -20000, "Raise all taxes (points: 5): about +$15000/month. Also cut $6000/month of costs, to have positive cash in 12 months.")]
        [InlineData(-12000, 4000, "Keep this balance ($4000/month) and do not spend: the cash is positive in about 3 months.")]
        public void ABankruptCityKnowsHowMuchAndUntilWhen(double balance, double flow, string start)
        {
            var f = new FinanceSnapshot { Balance = balance, MonthlyCashFlow = flow, IsBankrupt = true, Taxes = Taxes };
            Assert.StartsWith(start, Texts().Fix(Card(f, "finance|bankrupt")));
        }

        [Fact]
        public void WithoutTaxDataTheTextsHaveNoNumbers()
        {
            Assert.Equal(TextKeys.FinanceNegativeFix, Card(new FinanceSnapshot { MonthlyCashFlow = -10, ServiceCosts = 10 }, "finance|negative").FixKey);
            Assert.Equal(TextKeys.FinanceBankruptFix, Card(new FinanceSnapshot { Balance = -5, MonthlyCashFlow = -10, IsBankrupt = true }, "finance|bankrupt").FixKey);
        }

        [Fact]
        public void TaxesNeverGoUpToTheRateWhereABusinessEarnsNothing()
        {
            Assert.Equal(2, MoneyPlans.RaiseFor(new FinanceSnapshot { Taxes = new[] { new TaxLine(TaxClass.BasicRetail, 43f, 4300f) } }, 1000).Points);
            Assert.Null(MoneyPlans.RaiseFor(new FinanceSnapshot { Taxes = new[] { new TaxLine(TaxClass.BasicRetail, 45f, 4500f) } }, 1000));
        }

        // ---------- Debt payment ----------

        [Fact]
        public void TheDebtGoalSaysTheNewRateItsCostAndTheMonths()
        {
            // Debt 1,500,000 (75 % of the GDP): a point is 15,000. Half of 70,000 pays 2 points: 5 % to 7 %.
            var f = new FinanceSnapshot { MonthlyCashFlow = 70000, DebtTotal = 1500000, DebtRepaymentRate = 5, ModeledGdp = 2000000 };
            CoachAction action = Assert.Single(GoalCoach.Actions(Goal("ms_debt", 50f), new CoachInputs(f, null, null, null)));

            Assert.Equal("In the Budget window, raise the debt payment from 5% to 7%.", Texts().Do(action));
            Assert.Equal("The debt reaches the goal in about 6 months, not 8. \u00B7 Cost: about $30000/month", Texts().EffectAndCost(action));
        }

        [Fact]
        public void ATaxCutThatNeedsMoneySaysTheNewDebtRate()
        {
            // The goal (10 %) takes 10,000 of tax, the balance is 4,000: 6,000 are missing. A point of debt payment is 2,000: 5 % to 2 %.
            var f = new FinanceSnapshot
            {
                MonthlyCashFlow = 4000, DebtTotal = 200000, DebtRepaymentRate = 5, DebtPayment = 10000,
                Taxes = new[] { new TaxLine(TaxClass.LowIncome, 20f, 20000f) },
            };
            CoachAction action = GoalCoach.Actions(Goal("ms_taxes10", 10f), new CoachInputs(f, null, null, null)).Single(a => a.Do.Key == CoachKeys.DoDebtRateDown);

            Assert.Equal("In the Budget window, lower the debt payment from 5% to 2%.", Texts().Do(action));
            Assert.StartsWith("About $6000/month free now. The debt falls by half in about 35 months, not 14.", Texts().EffectAndCost(action));
        }

        [Fact]
        public void AHighDebtCardSaysTheRateThatTheBalanceAllows()
        {
            var f = new FinanceSnapshot { MonthlyCashFlow = 30000, DebtTotal = 600000, DebtLimit = 1000000, ModeledGdp = 1000000, DebtRepaymentRate = 1 };
            Assert.Equal("In the Budget window, raise the debt payment from 1% to 3%: it costs about $12000/month more. The debt falls below half of its limit in about 6 months.",
                Texts().Fix(Card(f, "finance|debt")));
        }

        // ---------- Budgets of buildings ----------

        private static BuildingReport Building(int lot, float budget, float cost, Category category = Category.Education, float users = 50f, float funding = 100f) =>
            new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { Snapshot(lot, budget, cost, category, users, funding) }, TestData.Calm()).Buildings.Single();

        private static BuildingSnapshot Snapshot(int lot, float budget, float cost, Category category = Category.Education, float users = 50f, float funding = 100f) => new()
        {
            LotIndex = lot, Category = category, TypeName = "School", IsBuilt = true, IsOpen = true, Users = users, Capacity = 100f, ExpectedCapacity = 100f,
            Workers = 10f, Jobs = 10f, BuildingBudget = budget, FundingPercent = funding, MonthlyCost = cost, Floors = 1, MaxFloors = 3,
        };

        [Fact]
        public void ALowBuildingBudgetSaysWhatTheFullBudgetCosts()
        {
            var texts = new ProblemTexts(Formatter("English"), v => "$" + Rounding.Whole(v));
            Assert.StartsWith("Raise the building's budget from 50% to 100% in its inspector: about $800/month more.", texts.Fix(Building(1, 50f, 800f).Diagnosis));
            Assert.Equal("Raise the building's budget in its inspector.", texts.Fix(Building(1, 0f, 0f).Diagnosis));

            CityReport two = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { Snapshot(1, 50f, 800f), Snapshot(2, 50f, 400f) }, TestData.Calm());
            ProblemGroup group = Assert.Single(two.Problems, g => g.Problem == ProblemId.LowBuildingBudget);
            Assert.Contains("(2): about $1200/month more in total", texts.Fix(group));
        }

        [Fact]
        public void TenPointsLessOfBudgetSaveInProportion()
        {
            Assert.Equal(100f, CostInsight.TenPointSaving(Snapshot(1, 100f, 1000f)), 3);
            Assert.Equal(200f, CostInsight.TenPointSaving(Snapshot(1, 50f, 1000f)), 3);
            Assert.Equal(0f, CostInsight.TenPointSaving(Snapshot(1, 10f, 1000f)));
            Assert.Equal(0f, CostInsight.TenPointSaving(Snapshot(1, 100f, 1000f, Category.Energy)));
        }

        [Fact]
        public void TheHospitalFundingHasItsCostAndItsHealth()
        {
            var home = new HomeHealthInput { LotIndex = 5, Residents = 10, HealthTarget = 20f, HasHospital = true, HospitalQuality = 40f };
            CityReport Report(float funding)
            {
                BuildingReport hospital = Building(1, 100f, 1000f, Category.Health, funding: funding);
                return new CityReport(new[] { hospital }, new List<CategorySummary>(), new List<ProblemGroup>()) { Health = new HealthOutlook { Homes = new[] { new HomeAtRisk(home, Severity.Critical, HomeHealth.Losses(home)) } } };
            }

            // 80 % to 100 %: the cost and the quality grow by a quarter: +250 a month, quality 40 to 50, 0.8 x 10 = 8 points.
            HospitalFunding f = HospitalFunding.Of(Report(80f));
            Assert.Equal(250.0, f.Monthly, 1);
            Assert.Equal(8, f.HealthPoints);
            Assert.Null(HospitalFunding.Of(Report(100f)));
        }

        // ---------- Business taxes ----------

        [Fact]
        public void NoJobDemandNamesTheTaxItsJobsAndItsCost()
        {
            var low = new ClassStats(32000, 10, 30f, 0, 60f, 0f, 0f, 60f, 0f);
            var input = new CoachInputs(new FinanceSnapshot { Taxes = Taxes }, new CityEconomy(low, null, null, new List<SchoolStats>(), 9f, 0f, 0f), null, null);

            CoachStep step = GoalCoach.Plan(Goal("ms_unemployment", 5f), input).Single(s => s.Key == CoachKeys.JobsNoneTax);

            // 32,000 x 0.33 x 0.5 / 160 = 33 jobs; 40,000 / 20 = 2,000 a month.
            Assert.Equal(33, step.Args[2]);
            Assert.Equal(2000f, ((MoneyArg)step.Args[3]).Value, 1);
        }

        [Fact]
        public void ABusinessAtRiskSaysTheJobsAndTheCostOfAPoint()
        {
            var demand = new DemandSnapshot(new[]
            {
                new DemandLine(TaxClass.BasicRetail, -80f, 100f, -100f, -80f, 100, 20f), new DemandLine(TaxClass.LowIncome, 0f, 100f, -100f, 0f, 32000, 10f),
            });
            var state = new CityState { Overview = new CityOverview { Demand = demand, Finance = new FinanceSnapshot { Taxes = Taxes } } };
            Advice card = new DemandAdvisor().Evaluate(new CitySnapshot(null, state, new Dictionary<CoverageService, ServiceNumbers>())).Single(a => a.Id == "demand|abandon");

            Assert.Contains("by 1 point: about 33 more jobs, for $2000/month less in taxes now.", Texts().Fix(card));
        }

        [Fact]
        public void TheUpperClassTaxSaysItsCost()
        {
            var middle = new ClassStats(1000, 10, 50f, 0, 80f, 0f, 0f, 60f, 0f);
            var input = new CoachInputs(new FinanceSnapshot { Taxes = Taxes }, new CityEconomy(null, middle, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null);
            CoachStep step = GoalCoach.Plan(Goal("ms_upper20", 20f), input).Single(s => s.Key == CoachKeys.ClassUpperTaxCost);

            Assert.Equal(new object[] { 10, 5000f, 10000f }, new[] { step.Args[0], ((MoneyArg)step.Args[1]).Value, ((MoneyArg)step.Args[2]).Value });
        }
    }
}
