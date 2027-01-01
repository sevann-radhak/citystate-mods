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
    /// <summary>2.7.0 part G: the land tax: the steps, the settled income, the raise for a deficit, and the card of spare cash.</summary>
    public class V270LandTaxTests
    {
        // A lot tile pays the rate: 100 tiles at 0.5 pay 50 a month. Settled: the income is the tiles times the rate.
        private static LandTaxLine Line(float rate, int? tiles, double? income = null) =>
            new(rate, income ?? (tiles ?? 0) * (double)rate, tiles);

        private static FinanceSnapshot Finance(LandTaxLine land, double flow = -100, double balance = 1000, double costs = 100) => new()
        {
            Balance = balance, MonthlyCashFlow = flow, LandTax = land, ServiceCosts = costs, AutoLoan = false,
        };

        [Fact]
        public void APerStepMoneyNeedsTiles()
        {
            Assert.Null(LandTaxMath.PerStep(Line(0.5f, null)));
            Assert.Null(LandTaxMath.PerStep(Line(0.5f, 0)));
            Assert.Equal(10.0, LandTaxMath.PerStep(Line(0.5f, 100)));
        }

        [Fact]
        public void SettledNeedsTilesAndAnIncomeOfTheSameRate()
        {
            Assert.False(LandTaxMath.Settled(Line(0.5f, null, 50)));
            Assert.True(LandTaxMath.Settled(Line(0.5f, 100, 50)));
            Assert.False(LandTaxMath.Settled(Line(0.6f, 100, 50)));      // the income is still the old rate's
            Assert.True(LandTaxMath.Settled(Line(0.6f, 100, 60)));
            Assert.False(LandTaxMath.Settled(Line(0.5f, 100, double.NaN)));
            Assert.False(LandTaxMath.Settled(Line(float.NaN, 100, 50)));
        }

        [Fact]
        public void AboveNeutralOnlyAboveTheHalf()
        {
            Assert.False(LandTaxMath.AboveNeutral(Line(0.5f, 100)));
            Assert.False(LandTaxMath.AboveNeutral(Line(0.4f, 100)));
            Assert.True(LandTaxMath.AboveNeutral(Line(0.6f, 100)));
            Assert.True(LandTaxMath.AboveNeutral(Line(1f, 100)));
            Assert.False(LandTaxMath.AboveNeutral(null));
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(0.1f)]
        [InlineData(0.5f)]
        [InlineData(0.6f)]
        [InlineData(1f)]
        public void EveryRateGivesItsTheStepMoneyWhenSettled(float rate)
        {
            Assert.Equal(10.0, LandTaxMath.PerStep(Line(rate, 100)));
        }

        [Fact]
        public void ARaiseIsWholeStepsUpToTheDeficitAndAtMostTwo()
        {
            LandTaxRaise one = LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), 15);   // 1 step is 10: 15 needs 1 whole step
            Assert.Equal(0.5, one.From);
            Assert.Equal(0.6, one.To);
            Assert.Equal(10.0, one.Gain);
            LandTaxRaise two = LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), 500);   // never more than 2 steps
            Assert.Equal(0.7, two.To);
            Assert.Equal(20.0, two.Gain);
        }

        [Fact]
        public void ARaiseNeverGoesAboveTheMaximum()
        {
            LandTaxRaise r = LandTaxMath.RaiseFor(Finance(Line(0.9f, 100, 90)), 500);
            Assert.Equal(1.0, r.To);
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(1f, 100, 100)), 500));   // no room
        }

        [Fact]
        public void NoRaiseWithoutNeedNoFiguresOrNotSettled()
        {
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), 0));
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(0.5f, null, 50)), 15));
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(0.6f, 100, 50)), 15));   // not settled yet
            Assert.Null(LandTaxMath.RaiseFor(Finance(null), 15));
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), double.NaN));
        }

        [Fact]
        public void TheSwitchTurnsTheFiguresOff()
        {
            Assert.Null(LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), 15, figures: false));
            Assert.Null(LandTaxMath.CutToNeutral(Finance(Line(0.7f, 100, 70)), figures: false));
            Assert.NotNull(LandTaxMath.RaiseFor(Finance(Line(0.5f, 100, 50)), 15, figures: true));
        }

        [Fact]
        public void ACutToNeutralCostsTheTilesAboveTheHalf()
        {
            LandTaxCut cut = LandTaxMath.CutToNeutral(Finance(Line(0.7f, 100, 70)));
            Assert.Equal(0.7, cut.From);
            Assert.Equal(0.5, cut.To);
            Assert.Equal(20.0, cut.Cost, 6);
            Assert.Null(LandTaxMath.CutToNeutral(Finance(Line(0.5f, 100, 50))));    // not above neutral
            Assert.Null(LandTaxMath.CutToNeutral(Finance(Line(0.7f, null, 70))));   // no tiles
        }

        private static List<Advice> Cards(FinanceSnapshot finance, int population = 50000)
        {
            var state = new CityState { Population = population, Overview = new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        [Fact]
        public void TheDeficitCardGetsTheRaiseAsASecondStepOnly()
        {
            Advice card = Assert.Single(Cards(Finance(Line(0.5f, 100, 50), flow: -100, balance: 1000)).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.NotNull(card.FixAfter);
            Assert.Equal(TextKeys.FinanceLandRaise, Assert.Single(card.FixAfter).Key);
        }

        [Fact]
        public void TheDeficitCardWithoutResidentsOrWithoutFiguresHasNoRaise()
        {
            Advice empty = Assert.Single(Cards(Finance(Line(0.5f, 100, 50)), population: 0).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.True(empty.FixAfter == null || empty.FixAfter.Count == 0);
            Advice noFigures = Assert.Single(Cards(Finance(Line(0.5f, null, 50))).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.True(noFigures.FixAfter == null || noFigures.FixAfter.Count == 0);
        }

        [Fact]
        public void ASpareCashCardAppearsForAHighTaxAndSpareCash()
        {
            // Rate 0.7 with 100 tiles: a cut costs 20 a month. Flow +50 after the cut is still 30: positive. Balance 1000 is above 3 months of 100.
            var f = Finance(Line(0.7f, 100, 70), flow: 50, balance: 1000, costs: 100);
            Advice card = Assert.Single(Cards(f).Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));
            Assert.Equal(Severity.Watch, card.Severity);
        }

        [Fact]
        public void TheSpareCashCardNeedsEveryCondition()
        {
            Assert.Empty(Cards(Finance(Line(0.7f, 100, 70), flow: 10, balance: 1000)).Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));   // 10 - 20 < 0
            Assert.Empty(Cards(Finance(Line(0.7f, 100, 70), flow: 50, balance: 200)).Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));  // not above the cushion
            Assert.Empty(Cards(Finance(Line(0.7f, 100, 70), flow: 50, balance: 1000) with { Provisional = true })
                .Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));
            Assert.Empty(Cards(Finance(Line(0.7f, 100, 70), flow: 50, balance: 1000) with { IsBankrupt = true })
                .Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));
            Assert.Empty(Cards(Finance(Line(0.5f, 100, 50), flow: 50, balance: 1000)).Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));
        }

        [Fact]
        public void WithoutLandTaxTheCardsAreTheSameAsBefore()
        {
            Assert.Empty(Cards(Finance(null, flow: 50, balance: 1000)).Where(a => a.TitleKey == TextKeys.FinanceLandTaxTitle));
            Advice card = Assert.Single(Cards(Finance(null, flow: -100, balance: 1000)).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.True(card.FixAfter == null || card.FixAfter.Count == 0);
        }
    }
}
