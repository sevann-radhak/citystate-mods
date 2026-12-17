using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.1.0: the finance rules, the finance cards and the payment lines of a plan.</summary>
    public class FinanceTests
    {
        private static FinanceSnapshot Finance(double balance = 1000, double flow = 0, double room = 0, bool autoLoan = true,
            double step = 100, double gdp = 0, double debt = 0, double limit = 0, bool bankrupt = false)
        {
            return new FinanceSnapshot
            {
                Balance = balance, MonthlyCashFlow = flow, AutoLoanRoom = room, AutoLoan = autoLoan, AutoLoanStep = step,
                ModeledGdp = gdp, DebtTotal = debt, DebtLimit = limit, IsBankrupt = bankrupt,
            };
        }

        // ---------- Months of cash ----------

        [Fact]
        public void APositiveCashFlowHasNoMonthsOfCash()
        {
            Assert.Null(FinanceMath.MonthsOfCash(Finance(flow: 50)));
            Assert.Null(FinanceMath.MonthsOfCash(Finance(flow: 0)));
        }

        [Fact]
        public void MonthsOfCashCountTheLoanRoomOnlyWhenTheLoanIsOn()
        {
            Assert.Equal(15, FinanceMath.MonthsOfCash(Finance(balance: 1000, room: 500, flow: -100)));
            Assert.Equal(10, FinanceMath.MonthsOfCash(Finance(balance: 1000, room: 500, flow: -100, autoLoan: false)));
        }

        [Fact]
        public void MonthsOfCashNeverGoBelowZero()
        {
            Assert.Equal(0, FinanceMath.MonthsOfCash(Finance(balance: -500, room: 0, flow: -100)));
        }

        // ---------- Payment ----------

        [Fact]
        public void APriceWithinTheCashIsPaidWithCash()
        {
            PaymentCheck c = FinanceMath.Check(Finance(balance: 1000, debt: 40), 1000);

            Assert.Equal(PayVerdict.Cash, c.Verdict);
            Assert.Equal(0, c.LoanAmount);
            Assert.Equal(40, c.DebtAfter);
        }

        [Fact]
        public void ALoanIsRoundedUpToTheStep()
        {
            // Missing 250 with a step of 100: three steps.
            PaymentCheck c = FinanceMath.Check(Finance(balance: 750, room: 1000, step: 100, debt: 200, gdp: 10000), 1000);

            Assert.Equal(PayVerdict.Loan, c.Verdict);
            Assert.Equal(300, c.LoanAmount);
            Assert.Equal(500, c.DebtAfter);
            Assert.Equal(5.0, c.DebtToGdpAfter);
        }

        [Fact]
        public void ALoanIsLimitedByTheRoom()
        {
            // Missing 250, room 250 with a step of 100: only 2 whole steps fit, so the price is not payable by the room rule
            // above, but the room itself covers it: the loan stops at the last whole step.
            PaymentCheck c = FinanceMath.Check(Finance(balance: 750, room: 250, step: 100), 1000);

            Assert.Equal(PayVerdict.Loan, c.Verdict);
            Assert.Equal(200, c.LoanAmount);
        }

        [Fact]
        public void WithoutGdpThereIsNoRatio()
        {
            Assert.Null(FinanceMath.Check(Finance(balance: 0, room: 1000, gdp: 0), 500).DebtToGdpAfter);
        }

        [Fact]
        public void APriceBeyondCashAndRoomCannotBePaid()
        {
            PaymentCheck c = FinanceMath.Check(Finance(balance: 100, room: 200), 1000);

            Assert.Equal(PayVerdict.CannotPay, c.Verdict);
            Assert.Equal(700, c.Missing);
        }

        [Fact]
        public void WithTheLoanOffOnlyTheCashCounts()
        {
            PaymentCheck c = FinanceMath.Check(Finance(balance: 100, room: 5000, autoLoan: false), 1000);

            Assert.Equal(PayVerdict.CannotPay, c.Verdict);
            Assert.Equal(900, c.Missing);
        }

        [Fact]
        public void NoFinanceOrNoPriceGivesNoCheck()
        {
            Assert.Null(FinanceMath.Check(null, 100));
            Assert.Null(FinanceMath.Check(Finance(), 0));
        }

        // ---------- Debt ----------

        [Fact]
        public void HighDebtIsAboveHalfTheLimit()
        {
            Assert.False(FinanceMath.IsHighDebt(Finance(debt: 500, limit: 1000)));
            Assert.True(FinanceMath.IsHighDebt(Finance(debt: 501, limit: 1000)));
            Assert.False(FinanceMath.IsHighDebt(Finance(debt: 501, limit: 0)));
        }

        // ---------- Cards ----------

        private static List<Advice> Cards(FinanceSnapshot finance)
        {
            var state = new CityState { Overview = finance == null ? null : new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        [Fact]
        public void WithoutFinanceDataThereAreNoCards()
        {
            Assert.Empty(Cards(null));
        }

        [Fact]
        public void ABankruptCityGetsOneCriticalCityWideCard()
        {
            Advice a = Assert.Single(Cards(Finance(balance: -5000, flow: -10, bankrupt: true)));

            Assert.Equal("finance|bankrupt", a.Id);
            Assert.Equal(Severity.Critical, a.Severity);
            Assert.Equal(Impact.CityWide, a.Impact);
            Assert.True(a.AnyCategory);
        }

        [Fact]
        public void ANegativeCashFlowIsRatedByTheMonthsOfCash()
        {
            // 15 months of cash: watch. 5 months: warning.
            Assert.Equal(Severity.Watch, Assert.Single(Cards(Finance(balance: 1000, room: 500, flow: -100))).Severity);
            Assert.Equal(Severity.Warning, Assert.Single(Cards(Finance(balance: 400, room: 100, flow: -100))).Severity);
        }

        [Fact]
        public void ANegativeCashFlowCardUsesTheEconomyImpact()
        {
            Advice a = Assert.Single(Cards(Finance(balance: 100, flow: -50)));

            Assert.Equal("finance|negative", a.Id);
            Assert.Equal(Impact.Economy, a.Impact);
        }

        [Fact]
        public void HighDebtGetsAWarningCard()
        {
            Advice a = Assert.Single(Cards(Finance(flow: 10, debt: 600, limit: 1000)));

            Assert.Equal("finance|debt", a.Id);
            Assert.Equal(Severity.Warning, a.Severity);
            Assert.Equal(60, a.Args[0]);
        }

        [Fact]
        public void AHealthyCityHasNoFinanceCards()
        {
            Assert.Empty(Cards(Finance(balance: 5000, flow: 100, debt: 100, limit: 1000)));
        }

        [Fact]
        public void TheFinanceCardsHaveTextsInEnglishAndSpanish()
        {
            foreach (string language in new[] { "English", "Spanish" })
            {
                var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
                formatter.SetLanguage(language);
                var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Service", v => "$" + Rounding.Whole(v));
                foreach (Advice a in Cards(Finance(balance: -100, flow: -50, debt: 600, limit: 1000, bankrupt: false)))
                {
                    Assert.DoesNotContain("cityadvisor.", texts.Title(a));
                    Assert.DoesNotContain("cityadvisor.", texts.Cause(a));
                    Assert.DoesNotContain("cityadvisor.", texts.Fix(a));
                }
            }
            Advice negative = Cards(Finance(balance: 100, flow: -50)).Single();
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            f.SetLanguage("English");
            Assert.Equal("The city loses $50 a month", new AdviceTexts(f, new ProblemTexts(f), _ => "x", v => "$" + Rounding.Whole(v)).Title(negative));
        }

        // ---------- Plan lines ----------

        private static IReadOnlyList<string> PlanLines(PaymentCheck payment)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            f.SetLanguage("English");
            var plan = new AdvicePlan
            {
                Site = new SitePlan(0, 0, 0, 5, 50f, 10, 100f, 300f, 100f),
                Building = new BuildingAdvice(100, 10, 2, 180f, 0.1f),
                Payment = payment,
            };
            return new PlanTexts(f, _ => "School", v => "$" + Rounding.Whole(v)).Lines(CoverageService.Elementary, plan);
        }

        [Fact]
        public void APlanWithoutPaymentHasNoPriceLine()
        {
            Assert.DoesNotContain(PlanLines(null), l => l.StartsWith("Building price"));
        }

        [Fact]
        public void APlanSaysThePriceAndHowToPayIt()
        {
            IReadOnlyList<string> cash = PlanLines(FinanceMath.Check(Finance(balance: 2000), 1000));
            Assert.Contains("Building price: about $1000.", cash);
            Assert.Equal("You can pay it with the cash.", cash.Last());

            IReadOnlyList<string> loan = PlanLines(FinanceMath.Check(Finance(balance: 500, room: 2000, step: 100, gdp: 10000), 1000));
            Assert.StartsWith("You can pay it with an automatic loan: the debt goes up to $500 (5% of GDP) and costs about $", loan.Last());

            IReadOnlyList<string> no = PlanLines(FinanceMath.Check(Finance(balance: 0, room: 0), 1000));
            Assert.Equal("You cannot pay it now: $1000 is missing.", no.Last());
        }

        [Fact]
        public void ThePlanOfAServiceCarriesThePaymentCheck()
        {
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f };
            var state = new CityState
            {
                Population = 100000,
                Overview = new CityOverview { Finance = Finance(balance: 150) },
            };
            var lots = Enumerable.Range(0, 10)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 20f, -1, -1f) }))
                .ToArray();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state, lots);
            var services = System.Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => numbers);

            Advice card = new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services))
                .Single(a => a.Plan != null && a.Service == CoverageService.Elementary);

            Assert.NotNull(card.Plan.Payment);
            Assert.Equal(card.Plan.Building.Blocks * 100.0, card.Plan.Payment.Price);
            Assert.Equal(PayVerdict.CannotPay, card.Plan.Payment.Verdict);
        }
    }
}
