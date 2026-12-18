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
            Assert.False(FinanceMath.IsHighDebt(Finance(debt: 500, limit: 1000, gdp: 1000)));
            Assert.True(FinanceMath.IsHighDebt(Finance(debt: 501, limit: 1000, gdp: 1000)));
            Assert.False(FinanceMath.IsHighDebt(Finance(debt: 501, limit: 0)));
        }

        // ---------- 1.3.0: the balance is provisional from a load until the first new month ----------

        [Fact]
        public void AProvisionalBalanceGivesNoMonthsOfCash()
        {
            FinanceSnapshot f = Finance(balance: 1000, flow: -100) with { Provisional = true };
            Assert.Null(FinanceMath.MonthsOfCash(f));
            Assert.Equal(FinanceVerdict.Deficit, FinanceView.Verdict(f));   // never "urgent" from months that are not known
            Assert.Null(FinanceMath.Spend(f, 0.0, 50.0).MonthsAfter);
            Assert.Equal(10, FinanceMath.MonthsOfCash(f with { Provisional = false }));
        }

        [Fact]
        public void TheNegativeCardSaysTheBalanceIsApproximateAndGivesNoMonths()
        {
            Advice card = Cards(Finance(balance: 1000, flow: -100) with { Provisional = true }).Single(a => a.TitleKey == TextKeys.FinanceNegativeTitle);
            Assert.Equal(TextKeys.FinanceNegativeCauseProvisional, card.CauseKey);
            Assert.Equal(TextKeys.ConsequenceFinanceNegativeProvisional, card.ConsequenceKey);
            Assert.Equal(Severity.Watch, card.Severity);
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> loc = LocFiles.Load(file);
                foreach (string key in new[] { TextKeys.CityHeadFlowProvisional, TextKeys.CityVerdictDeficitProvisional,
                    TextKeys.FinanceNegativeCauseProvisional, TextKeys.ConsequenceFinanceNegativeProvisional })
                {
                    Assert.True(loc.ContainsKey(key), file + " " + key);
                }
                Assert.DoesNotContain("{1}", loc[TextKeys.FinanceNegativeCauseProvisional]);
            }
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
            Advice a = Assert.Single(Cards(Finance(flow: 10, debt: 600, limit: 1000, gdp: 1000)));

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

        [Fact]
        public void TheMoneyLineSaysLessThanAMonthInsteadOfZeroMonths()
        {
            foreach (string language in new[] { "English", "Spanish" })
            {
                var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
                f.SetLanguage(language);
                var texts = new AdviceTexts(f, new ProblemTexts(f), _ => "x", v => "$" + Rounding.Whole(v));
                var pay = new PaymentCheck(218000, PayVerdict.CannotPay, 0, 0, null, 98537);
                string zero = texts.Money(new Advice { Spend = new SpendCheck(pay, 27160, -8519, -35679, 0, MoneyRisk.CannotPay) });
                string three = texts.Money(new Advice { Spend = new SpendCheck(pay, 27160, -8519, -35679, 3, MoneyRisk.Danger) });
                Assert.Contains(f.Get(TextKeys.FinanceNegativeCauseNow), zero);
                Assert.DoesNotContain(f.Get(TextKeys.MoneyMonthsAfter, 0), zero);
                Assert.Contains(f.Get(TextKeys.MoneyMonthsAfter, 3), three);
            }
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

        // ---------- 1.3.0 C1: spare cash ----------

        /// <summary>Costs 100 000 a month, 10 000 of debt payment; the debt interest is the debt times the rate.</summary>
        private static FinanceSnapshot Spare(double balance = 1000000, double debt = 0, double reserves = 0, double flow = 20000,
            double rate = 0.005, float inflation = 2f)
        {
            return new FinanceSnapshot
            {
                Balance = balance, MonthlyCashFlow = flow, ServiceCosts = 100000, DebtPayment = 10000, DebtInterest = debt * rate,
                DebtTotal = debt, DebtRepaymentRate = 1, ManualStep = 50000, ReserveMax = 10000000, Reserves = reserves,
                InflationRate = inflation,
            };
        }

        [Fact]
        public void NoSpareCashAdviceWithANegativeMonthlyBalance()
        {
            Assert.Null(FinanceMath.IdleCash(Spare(flow: -1)));
        }

        [Fact]
        public void NoSpareCashAdviceWhenBankrupt()
        {
            Assert.Null(FinanceMath.IdleCash(Spare() with { IsBankrupt = true }));
        }

        [Fact]
        public void NoSpareCashAdviceWhenTheSpareIsLessThanAStep()
        {
            // Cushion 3 x (100 000 + 10 000 + 10 000) = 360 000; the spare is 40 000, less than the 50 000 step. No fund to move.
            Assert.Null(FinanceMath.IdleCash(Spare(balance: 400000, debt: 2000000)));
        }

        [Fact]
        public void DebtCaseSpendsTheWholeStepsOfTheSpare()
        {
            // Cushion 360 000, spare 640 000 = 12 whole steps of 50 000; the debt is larger.
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(debt: 2000000));

            Assert.Equal(IdleCase.Debt, idle.Case);
            Assert.Equal(600000, idle.Amount, 6);
            Assert.Equal(12, idle.Presses);
            Assert.Equal(50000, idle.PerPress, 6);
            Assert.Equal(400000, idle.KeptCash, 6);
            Assert.Equal(600000 * (0.005 + 0.01), idle.MonthlyGain, 6);   // rate 0.5 % + repayment 1 %
            Assert.Equal(1000000 * 2 / 100.0 / 12.0, idle.InflationLoss, 6);
        }

        [Fact]
        public void DebtCaseOfLessThanAStepPaysTheDebtInOneTime()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(debt: 30000));

            Assert.Equal(IdleCase.Debt, idle.Case);
            Assert.Equal(30000, idle.Amount, 6);
            Assert.Equal(1, idle.Presses);
            Assert.Equal(30000, idle.PerPress, 6);
        }

        [Fact]
        public void FundCaseInvestsTheSpareInTheFund()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(reserves: 100000));

            Assert.Equal(IdleCase.Fund, idle.Case);
            Assert.Equal(650000, idle.Amount, 6);
            Assert.Equal(13, idle.Presses);
            Assert.Equal(350000, idle.KeptCash, 6);
        }

        [Fact]
        public void FundCaseStopsAtTheMaximumOfTheFund()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(reserves: 9800000));

            Assert.Equal(IdleCase.Fund, idle.Case);
            Assert.Equal(200000, idle.Amount, 6);
            Assert.Equal(4, idle.Presses);
        }

        [Fact]
        public void AFullFundGivesNoFundCase()
        {
            Assert.Null(FinanceMath.IdleCash(Spare(reserves: 10000000)));
        }

        [Fact]
        public void FundWithDebtMovesTheSmallerOfFundAndDebt()
        {
            // The spare is less than a step, so the debt case does not apply: the fund pays the debt (2 % a year against 6 %).
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(balance: 390000, debt: 2000000, reserves: 300000));

            Assert.Equal(IdleCase.FundDebt, idle.Case);
            Assert.Equal(300000, idle.Amount, 6);
            Assert.Equal(300000 * 0.005, idle.MonthlyGain, 6);   // inflation 2 % = the fund's 2 %: only the debt rate counts
            Assert.Equal(6.0, idle.DebtRatePerYear, 6);
        }

        [Fact]
        public void TheDebtCaseComesBeforeTheFundWithDebt()
        {
            Assert.Equal(IdleCase.Debt, FinanceMath.IdleCash(Spare(debt: 2000000, reserves: 300000))!.Case);
        }

        [Fact]
        public void TheInterestOfTheDebtIsReadFromTheGame()
        {
            // The game's interest is 2 % of the debt a month, not the base game's 0.5 %.
            var f = new FinanceSnapshot { DebtTotal = 2000000, DebtInterest = 40000 };

            Assert.Equal(0.02, FinanceMath.InterestRate(f), 9);
            Assert.Equal(0.005, FinanceMath.InterestRate(new FinanceSnapshot()), 9);   // no debt: the base game's 0.5 %
        }

        [Fact]
        public void TheLoanPaymentOfTheCheckUsesTheReadInterest()
        {
            var f = new FinanceSnapshot
            {
                Balance = 100, AutoLoan = true, AutoLoanRoom = 10000, AutoLoanStep = 100, DebtTotal = 2000000, DebtInterest = 20000,
                DebtRepaymentRate = 5, ModeledGdp = 10000000,
            };

            PaymentCheck pay = FinanceMath.Check(f, 1000);

            Assert.Equal(PayVerdict.Loan, pay.Verdict);
            Assert.Equal(900 * (0.05 + 0.01), pay.LoanMonthly, 6);   // the loan 900; rate 5 % + interest 1 % (read from the game)
        }

        [Fact]
        public void ATutorialDebtWithNoInterestGivesNoSpareCashAdvice()
        {
            Assert.Null(FinanceMath.IdleCash(Spare(debt: 2000000, rate: 0)));
        }

        [Fact]
        public void ADebtUnderOneCountsAsNoDebt()
        {
            Assert.Equal(IdleCase.Fund, FinanceMath.IdleCash(Spare(debt: 0.4)).Case);
        }

        [Fact]
        public void TheKeptCashIsAlwaysAtLeastTheCushion()
        {
            foreach (FinanceSnapshot f in new[] { Spare(debt: 7000, balance: 700000), Spare(reserves: 100000) })
            {
                IdleCashAdvice idle = FinanceMath.IdleCash(f);
                Assert.NotNull(idle);
                Assert.True(idle.KeptCash >= 3 * (100000 + 10000 + f.DebtInterest), "kept " + idle.KeptCash);
            }

            IdleCashAdvice small = FinanceMath.IdleCash(Spare(debt: 7000, balance: 700000));
            Assert.Equal(7000, small.Amount);
            Assert.Equal(693000, small.KeptCash);
        }

        [Fact]
        public void TheFundToDebtCaseTakesWholePressesOutOfTheFund()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(balance: 360000, debt: 70000, reserves: 120000));   // spare 28 950: less than one step

            Assert.Equal(IdleCase.FundDebt, idle.Case);
            Assert.Equal(70000, idle.Amount);
            Assert.Equal(100000, idle.Withdrawn);
            Assert.Equal(50000, idle.PerPress);
        }

        [Fact]
        public void TheFundCaseUsesTheInvestStep()
        {
            IdleCashAdvice idle = FinanceMath.IdleCash(Spare(reserves: 100000) with { InvestStep = 100000 });

            Assert.Equal(IdleCase.Fund, idle.Case);
            Assert.Equal(600000, idle.Amount);
            Assert.Equal(6, idle.Presses);
        }

        [Fact]
        public void TheFinanceAdvisorGivesOneSpareCashCardAtWatchLevel()
        {
            var city = new CityState { Overview = new CityOverview { Finance = Spare(debt: 2000000) } };
            CitySnapshot snapshot = new(null, city, new Dictionary<CityAdvisor.src.Core.Coverage.CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>());

            Advice card = new FinanceAdvisor().Evaluate(snapshot).Single(a => a.Id.StartsWith("finance|idle", System.StringComparison.Ordinal));

            Assert.Equal("finance|idleDebt", card.Id);
            Assert.Equal(Severity.Watch, card.Severity);
            Assert.False(card.IsProblem);
            Assert.Equal(TextKeys.FinanceIdleDebtConsequence, card.ConsequenceKey);
            Assert.Equal(10, card.Args.Count);   // 1.3.0 audit: the {9} argument is the name of the Budget button
        }

        [Fact]
        public void EveryIdleCardReadsInEnglishWithAllItsPlaceholdersFilled()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
            FinanceSnapshot[] cases =
            {
                Spare(debt: 2000000), Spare(reserves: 100000), Spare(balance: 390000, debt: 2000000, reserves: 300000),
            };
            foreach (FinanceSnapshot f in cases)
            {
                var city = new CityState { Overview = new CityOverview { Finance = f } };
                CitySnapshot snapshot = new(null, city, new Dictionary<CityAdvisor.src.Core.Coverage.CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>());
                Advice card = new FinanceAdvisor().Evaluate(snapshot).Single(a => a.Id.StartsWith("finance|idle", System.StringComparison.Ordinal)
                    || a.Id == "finance|fundDebt");

                Assert.False(string.IsNullOrWhiteSpace(texts.Title(card)));
                Assert.False(string.IsNullOrWhiteSpace(texts.Cause(card)));
                Assert.False(string.IsNullOrWhiteSpace(texts.Fix(card)));
                foreach (string text in new[] { texts.Title(card), texts.Cause(card), texts.Fix(card), texts.Consequence(card) })
                {
                    Assert.DoesNotContain("{", text);   // an unfilled placeholder would show here
                    Assert.DoesNotContain("}", text);
                }
            }
        }
    }
}
