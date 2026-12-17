using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part E: money on every suggestion, trends, counts and the map focus of all the alerts.</summary>
    public class V120MoneyFocusTests
    {
        private static FinanceSnapshot Money(double balance = 2000, double flow = 500, bool loan = false, double room = 0, double step = 100,
            int rate = 5, double debt = 0, double gdp = 10000)
        {
            return new FinanceSnapshot
            {
                Balance = balance, MonthlyCashFlow = flow, AutoLoan = loan, AutoLoanRoom = room, AutoLoanStep = step,
                DebtRepaymentRate = rate, DebtTotal = debt, ModeledGdp = gdp,
            };
        }

        // ---------- 1. Spend ----------

        [Fact]
        public void ACashSpendWithAPositiveBalanceIsFine()
        {
            SpendCheck s = FinanceMath.Spend(Money(), 1000, 100);

            Assert.Equal(PayVerdict.Cash, s.Pay.Verdict);
            Assert.Equal(400, s.FlowAfter, 3);
            Assert.Null(s.MonthsAfter);
            Assert.Equal(MoneyRisk.Fine, s.Risk);
        }

        [Fact]
        public void ABalanceThatTurnsNegativeIsStrainWithTheMonthsTheCashLasts()
        {
            SpendCheck s = FinanceMath.Spend(Money(flow: 50), 1000, 100);

            Assert.Equal(-50, s.FlowAfter, 3);
            Assert.Equal(20, s.MonthsAfter);   // (2000 - 1000) / 50
            Assert.Equal(MoneyRisk.Strain, s.Risk);
        }

        [Fact]
        public void ALoanAddsItsPaymentAndInterestToTheMonthlyCost()
        {
            FinanceSnapshot f = Money(balance: 500, flow: 100, loan: true, room: 2000, rate: 5);

            SpendCheck s = FinanceMath.Spend(f, 1000, 10);

            Assert.Equal(PayVerdict.Loan, s.Pay.Verdict);
            Assert.Equal(500, s.Pay.LoanAmount, 3);
            Assert.Equal(500 * ((5 / 100.0) + FinanceMath.DebtMonthlyInterest), s.Pay.LoanMonthly, 6);
            Assert.Equal(100 - 10 - s.Pay.LoanMonthly, s.FlowAfter, 6);
        }

        [Fact]
        public void WhatCannotBePaidIsCannotPayAndSixMonthsOrLessIsDanger()
        {
            Assert.Equal(MoneyRisk.CannotPay, FinanceMath.Spend(Money(balance: 0), 1000, 0).Risk);
            SpendCheck danger = FinanceMath.Spend(Money(balance: 500, flow: 0), 0, 100);
            Assert.Equal(5, danger.MonthsAfter);
            Assert.Equal(MoneyRisk.Danger, danger.Risk);
            Assert.Null(FinanceMath.Spend(Money(), 0, 0));
            Assert.Null(FinanceMath.Spend(null, 1000, 1));
        }

        // ---------- 2. Parts ----------

        [Fact]
        public void ThePartsOfTheBalanceAddUpToTheMonthlyCashFlow()
        {
            var f = new FinanceSnapshot
            {
                TaxRevenue = 10000, ServiceCosts = 11563, DebtPayment = 6218, DebtInterest = 3109, InflationLoss = 1672, MonthlyCashFlow = -11979,
            };

            (double taxes, double payment, double interest, double inflation, double fund) = FinanceMath.Parts(f);

            Assert.Equal(-1563, taxes, 3);
            Assert.Equal(-6218, payment, 3);
            Assert.Equal(-3109, interest, 3);
            Assert.Equal(-1672, inflation, 3);
            Assert.Equal(583, fund, 3);
            Assert.Equal(f.MonthlyCashFlow, taxes + payment + interest + inflation + fund, 3);
        }

        // ---------- 3. Taxes goal ----------

        private static MilestoneGoalView TaxGoal() => new() { LabelKey = "ms_taxes10", Target = 10f, AtMost = true, Value = 15f, Unit = "%" };

        private static IReadOnlyList<CoachStep> TaxPlan(FinanceSnapshot f) => GoalCoach.Plan(TaxGoal(), new CoachInputs(f, null, null, null));

        private static FinanceSnapshot TaxCity(int rate, double flow, double balance = 100000)
        {
            return new FinanceSnapshot
            {
                MonthlyCashFlow = flow, Balance = balance, DebtTotal = 621800, DebtRepaymentRate = rate, DebtPayment = 621800 * rate / 100.0,
                DebtInterest = 3109, ModeledGdp = 2000000,
                Taxes = new[] { new TaxLine(TaxClass.LowIncome, 15f, 30000f) },
            };
        }

        [Fact]
        public void TheDebtStepSaysWhatThePaymentTakesAndNothingAtZeroPercent()
        {
            CoachStep step = TaxPlan(TaxCity(1, 1000)).Single(s => s.Key == CoachKeys.TaxDebtPay);

            Assert.Equal(6218f, ((MoneyArg)step.Args[0]).Value, 0);
            Assert.Equal(1, step.Args[1]);
            Assert.DoesNotContain(TaxPlan(TaxCity(0, 1000)), s => s.Key == CoachKeys.TaxDebtPay);
        }

        [Fact]
        public void ACutThatTurnsTheBalanceNegativeSaysHowLongTheCashLasts()
        {
            IReadOnlyList<CoachStep> steps = TaxPlan(TaxCity(1, 1000, balance: 50000));

            CoachStep months = steps.Single(s => s.Key == CoachKeys.TaxMonths);
            Assert.Equal((int)System.Math.Floor(50000.0 / (10000 - 1000)), months.Args[0]);
            Assert.DoesNotContain(TaxPlan(TaxCity(1, 20000)), s => s.Key == CoachKeys.TaxMonths);
            Assert.DoesNotContain(steps, s => s.Key == CoachKeys.TaxSources);   // No Oversized building: no step to find that money
        }

        // ---------- 4. Finance card ----------

        [Fact]
        public void WhenTheTaxesPayTheServicesTheFixIsAboutTheDebt()
        {
            FinanceSnapshot f = new() { Balance = 100000, MonthlyCashFlow = -5000, TaxRevenue = 12000, ServiceCosts = 10000, DebtPayment = 4000, DebtInterest = 2000 };
            var state = new CityState { Overview = new CityOverview { Finance = f } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            Advice debt = new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>())).Single();
            Assert.Equal(TextKeys.FinanceNegativeFixDebt, debt.FixKey);

            f = f with { TaxRevenue = 8000 };
            state = new CityState { Overview = new CityOverview { Finance = f } };
            report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            Advice other = new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>())).Single();
            Assert.Equal(TextKeys.FinanceNegativeFix, other.FixKey);
        }

        // ---------- 5. Crime budget ----------

        [Fact]
        public void ABudgetStepIsNotFree()
        {
            System.Reflection.MethodInfo isFree = typeof(CrimeOutlook).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                .First(m => m.Name == "IsFree");

            Assert.True((bool)isFree.Invoke(null, new object[] { CrimeAction.Wait }));
            Assert.True((bool)isFree.Invoke(null, new object[] { CrimeAction.MiddleClass }));
            Assert.False((bool)isFree.Invoke(null, new object[] { CrimeAction.SchoolBudget }));
            Assert.False((bool)isFree.Invoke(null, new object[] { CrimeAction.PoliceBudget }));
        }

        // ---------- 6. Capacity diagnosis ----------

        [Fact]
        public void ExpandAndFundingCostGrowInProportion()
        {
            var b = new BuildingSnapshot { Capacity = 100f, ExpectedCapacity = 100f, ExpandCapacity = 150f, MonthlyCost = 1000f, FundingPercent = 50f };
            var full = new BuildingSnapshot { Capacity = 100f, ExpectedCapacity = 100f, ExpandCapacity = 150f, MonthlyCost = 1000f, FundingPercent = 100f };

            Diagnosis d = CapacityDiagnosis.Of(Severity.Warning, ProblemId.Full, b);

            Assert.Equal(500f, d.ExpandMonthly, 3);
            Assert.Equal(1000f, d.FundingMonthly, 3);
            Assert.Equal(0f, CapacityDiagnosis.Of(Severity.Warning, ProblemId.Full, full).FundingMonthly);
        }

        // ---------- 7. Jobs alert ----------

        [Fact]
        public void TheTaxFixSaysWhatOnePointCostsInTaxes()
        {
            var jobs = new JobsSnapshot
            {
                Workforce = 20000, Jobless = 3000, Rate = 15f, FreeBusinessJobs = 800, ResidentialDemand = 10, LC = 100000, MC = 20000, UC = 0,
                Sectors = new[] { new SectorJobs(0, 0f, 8f, 100) },
            };
            var counts = new int[64];
            counts[(int)GameAlert.Unemployed] = 36;
            var city = new CityState
            {
                Population = 50000, GameAlerts = counts, Jobs = jobs, AlertSpots = new List<AlertSpot>(), AlertLots = new List<AlertLot>(),
                Overview = new CityOverview { Finance = new FinanceSnapshot { Taxes = new[] { new TaxLine(TaxClass.BasicRetail, 8f, 800f) } } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);

            Advice card = new AlertAdvisor().Evaluate(new CitySnapshot(report, city, new Dictionary<CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>())).Single();

            Assert.Equal(AlertKeys.JobsFixTax, card.FixKey);
            Assert.Equal(100f, ((MoneyArg)card.Args[8]).Value, 3);
        }

        // ---------- 8. City trends ----------

        private static CitySample Sample(int pop, double tax = 1000, double costs = 800, double flow = 200, double balance = 5000) => new(pop, tax, costs, flow, balance);

        [Fact]
        public void TheTrendsNeedTwoSamplesAndLookBackUpToThreeMonths()
        {
            var h = new CityTrendHistory();
            Assert.Equal(0, h.Of(null).Span);
            h.Record(Sample(1000));
            Assert.Equal(0, h.Of(null).Span);
            h.Record(Sample(1100, tax: 1100));
            Assert.Equal(1, h.Of(5).Span);
            Assert.Equal(10.0, h.Of(5).TaxChangePercent.Value, 3);
            Assert.Equal(5, h.Of(5).PopulationChange30);
            h.Record(Sample(1200)); h.Record(Sample(1300)); h.Record(Sample(1400, tax: 2000));
            CityTrends t = h.Of(null);
            Assert.Equal(3, t.Span);
            Assert.Equal((2000.0 - 1100.0) / 1100.0 * 100.0, t.TaxChangePercent.Value, 3);   // Against the sample three months back
            Assert.Null(t.PopulationChange12);
        }

        [Fact]
        public void ItKeepsTwentyFiveSamplesAndTheYearNeedsThirteen()
        {
            var h = new CityTrendHistory();
            for (int i = 0; i < 30; i++)
            {
                h.Record(Sample(1000 + i));
            }
            Assert.Equal(CityTrendHistory.MaxSamples, h.Samples.Count);
            Assert.Equal(12, h.Of(null).PopulationChange12);

            var short12 = new CityTrendHistory();
            for (int i = 0; i < 12; i++)
            {
                short12.Record(Sample(1000 + i));
            }
            Assert.Null(short12.Of(null).PopulationChange12);
            short12.Record(Sample(1012));
            Assert.Equal(12, short12.Of(null).PopulationChange12);
        }

        [Fact]
        public void RestoringAnEmptyListLeavesNoSamples()
        {
            var h = new CityTrendHistory();
            h.Record(Sample(1));
            h.Restore(null);
            Assert.Empty(h.Samples);
        }

        // ---------- 9. Counts ----------

        private static Advice Card(string id, Severity severity, bool any = false, Category category = Category.Education, int places = 0, int homes = 1,
            SpendCheck spend = null)
        {
            return new Advice
            {
                Id = id, Severity = severity, AnyCategory = any, Category = category, Homes = homes, Spend = spend,
                Places = Enumerable.Range(0, places).Select(i => new MapTarget(i * 10f + homes, 0f, 0f)).ToList(),
            };
        }

        [Fact]
        public void CityAndServicesProblemsAddUpToAllTheProblemCards()
        {
            Advice[] cards =
            {
                Card("alert|jobs", Severity.Critical, true), Card("crime|1", Severity.Warning, category: Category.Security), Card("a|1", Severity.Warning),
                Card("w|1", Severity.Watch), Card("finance|negative", Severity.Warning, true),
            };

            ProblemCounts.Totals t = ProblemCounts.Split(cards);

            Assert.Equal(3, t.City);
            Assert.True(t.CityCritical);
            Assert.Equal(1, t.Services);
            Assert.False(t.ServicesCritical);
            Assert.Equal(cards.Count(c => c.IsProblem), t.City + t.Services);
        }

        // ---------- 10. Focus places ----------

        [Fact]
        public void TheFocusTakesOnePlacePerCardInTurnsAndDropsDuplicates()
        {
            Advice a = Card("alert|a", Severity.Critical, true, places: 3, homes: 1);
            Advice b = Card("alert|b", Severity.Warning, true, places: 2, homes: 2);
            IReadOnlyList<Advice> cards = FocusPlaces.Cards(new[] { b, a, Card("x|1", Severity.Warning, places: 2), Card("alert|none", Severity.Warning, true) });

            Assert.Equal(new[] { "alert|a", "alert|b" }, cards.Select(c => c.Id));   // Most severe first; no city card without places; no service card
            List<(int Card, MapTarget At)> union = FocusPlaces.Union(cards, 200);
            Assert.Equal(new[] { 0, 1, 0, 1, 0 }, union.Select(u => u.Card));
            Assert.Equal(3, FocusPlaces.Union(cards, 3).Count);

            // The same whole metre: the first card keeps it.
            Advice same = Card("alert|c", Severity.Warning, true, places: 1, homes: 1);
            Assert.Equal(new[] { 0 }, FocusPlaces.Union(new[] { a, same }, 1).Select(u => u.Card));
            Assert.Equal(3, FocusPlaces.Union(new[] { a, same }, 200).Count);
        }

        // ---------- 11. Money pass and order ----------

        [Fact]
        public void OnlyACardWithAPlanGetsTheMoneyCheckAndTheUnaffordableGoLast()
        {
            FinanceSnapshot f = Money(balance: 0, flow: 100);
            Advice plain = Card("a|1", Severity.Warning);
            Advice planned = Card("a|2", Severity.Warning) with
            {
                Plan = new AdvicePlan { Payment = FinanceMath.Check(f, 5000), Building = new BuildingAdvice(100, 10, 1, 10f, 0f) },
            };

            IReadOnlyList<Advice> result = MoneyPass.Apply(new[] { plain, planned }, f);

            Assert.Null(result[0].Spend);
            Assert.Equal(MoneyRisk.CannotPay, result[1].Spend.Risk);
            Assert.True(result[1].IsUnaffordable);
            Assert.Equal(new[] { "a|1", "a|2" }, ProblemSections.MoneyLast(new[] { result[1], result[0] }).Select(c => c.Id));
            Assert.Equal("a|1", ProblemSections.First(new Advice[0], new[] { result[1], result[0] }).Id);   // "First" never goes to a card that cannot be paid
            Assert.Null(ProblemSections.First(new[] { result[1] }, new Advice[0]));
        }
    }
}
