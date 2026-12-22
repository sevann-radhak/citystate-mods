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
    /// <summary>1.4.0 C1: spare cash and the residential tax goal of the star, in one model.</summary>
    public class V140CashTests
    {
        private static MilestoneGoalView TaxGoal(bool met = false) => new() { LabelKey = "ms_taxes10", Value = 12f, Target = 10f, AtMost = true, Met = met };

        /// <summary>Costs 100 000 a month; the low income tax is 12 % for 12 000 a month: one point is 1 000.</summary>
        private static FinanceSnapshot Cash(double debt = 0, double flow = 20000)
        {
            return new FinanceSnapshot
            {
                Balance = 1000000, MonthlyCashFlow = flow, ServiceCosts = 100000, DebtPayment = 10000, DebtInterest = debt * 0.005,
                DebtTotal = debt, DebtRepaymentRate = 1, ManualStep = 50000, InvestStep = 50000, ReserveMax = 10000000,
                InflationRate = 2f, Taxes = new[] { new TaxLine(TaxClass.LowIncome, 12f, 12000f), new TaxLine(TaxClass.BasicOffice, 15f, 9000f) },
            };
        }

        [Fact]
        public void WithDebtTheCardSaysHowManyTaxPointsTheGainPays()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Cash(debt: 600000), TaxGoal());

            Assert.Equal(IdleCase.Debt, idle.Case);
            Assert.Equal(9000.0, idle.MonthlyGain, 3);
            Assert.Equal(2, idle.TaxPoints);   // 9 points paid, 2 to the goal
            Assert.Equal(1000.0, idle.TaxPerPoint, 3);
        }

        [Fact]
        public void WithoutDebtAndTheTaxGoalOpenTheCardLowersTheTaxBeforeTheFund()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Cash(flow: 1500), TaxGoal());

            Assert.Equal(IdleCase.Tax, idle.Case);
            Assert.Equal(1, idle.TaxPoints);
            Assert.Equal(-1000.0, idle.MonthlyGain, 3);
        }

        [Fact]
        public void WhenTheTaxGoalIsMetTheFundComesBack()
        {
            Assert.Equal(IdleCase.Fund, FinanceMath.IdleCash(Cash(), TaxGoal(met: true)).Case);
            Assert.Equal(IdleCase.Fund, FinanceMath.IdleCash(Cash(), null).Case);
        }

        [Fact]
        public void WhenTheBalancePaysNoPointTheFundStays()
        {
            Assert.Equal(IdleCase.Fund, FinanceMath.IdleCash(Cash(flow: 900), TaxGoal()).Case);
        }

        [Theory]
        [InlineData(20000.0, "cityadvisor.finance.idleTax.fix")]
        [InlineData(1500.0, "cityadvisor.finance.idleTax.fix.one")]
        public void TheTaxCardUsesTheGoalNumbers(double flow, string fixKey)
        {
            var state = new CityState
            {
                Overview = new CityOverview { Finance = Cash(flow: flow), Milestones = new MilestoneSnapshot { Goals = new[] { TaxGoal() } } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            Advice card = new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "finance|idleTax");

            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal(fixKey, card.FixKey);
            Assert.Equal(12, card.Args[2]);
            Assert.Equal(10, card.Args[3]);
        }

        [Fact]
        public void TheDebtCardWithTheTaxGoalUsesTheTaxFix()
        {
            var state = new CityState
            {
                Overview = new CityOverview { Finance = Cash(debt: 600000), Milestones = new MilestoneSnapshot { Goals = new[] { TaxGoal() } } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            Advice card = new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "finance|idleDebt");

            Assert.Equal(TextKeys.FinanceIdleDebtFixTax, card.FixKey);
        }
    }
}
