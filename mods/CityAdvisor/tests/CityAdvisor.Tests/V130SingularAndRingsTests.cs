using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0: "1 point" and not "1 points", and the 400 m rings of closed services.</summary>
    public class V130SingularAndRingsTests
    {
        private static string Render(string language, TextRef text)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            var texts = new AdviceTexts(f, new ProblemTexts(f, v => "$" + Rounding.Whole(v)), _ => "School", v => "$" + Rounding.Whole(v), k => k);
            return texts.Do(new CoachAction(text, null, new CoachCost(CoachCostKind.Free)));
        }

        private static CoachAction TaxAction(float flow)
        {
            // Homes pay 20,000 at 20 %: one point is 1,000 a month. The goal (10 %) costs more than the balance.
            var f = new FinanceSnapshot { MonthlyCashFlow = flow, Taxes = new[] { new TaxLine(TaxClass.LowIncome, 20f, 20000f) } };
            var goal = new MilestoneGoalView { LabelKey = "ms_taxes10", Target = 10f, AtMost = true, Met = false, Value = 20f, Unit = "%" };
            return GoalCoach.Actions(goal, new CoachInputs(f, null, null, null)).Single(a => a.Do.Key.StartsWith(CoachKeys.DoTaxPoints));
        }

        [Theory]
        [InlineData(1500f, "Spanish", "Baja los impuestos de vivienda 1 punto ahora y luego 1 punto al mes.")]
        [InlineData(2500f, "Spanish", "Baja los impuestos de vivienda 2 puntos ahora y luego 1 punto al mes.")]
        [InlineData(1500f, "English", "Lower the home taxes 1 point now, then 1 point a month.")]
        public void OnePointIsSingular(float flow, string language, string expected)
        {
            Assert.Equal(expected, Render(language, TaxAction(flow).Do));
        }

        private static BuildingReport Building(CoverageService? service, bool open, bool built = true)
        {
            return new BuildingReport(new BuildingSnapshot { Service = service, IsOpen = open, IsBuilt = built }, 1, Diagnosis.Ok, 0f);
        }

        [Fact]
        public void AClosedServiceHasItsRingToo()
        {
            Assert.True(RingRules.HasRing(Building(CoverageService.Elementary, true)));
            Assert.True(RingRules.HasRing(Building(CoverageService.Hospital, false)));
            Assert.False(RingRules.HasRing(Building(CoverageService.Hospital, false, false)));
            Assert.False(RingRules.HasRing(Building(null, true)));
        }

        [Fact]
        public void OnlyTheRingOfAClosedServiceIsGrey()
        {
            Assert.True(RingRules.IsGrey(Building(CoverageService.Hospital, false)));
            Assert.False(RingRules.IsGrey(Building(CoverageService.Hospital, true)));
            Assert.False(RingRules.IsGrey(Building(null, false)));
            Assert.False(RingRules.IsGrey(Building(CoverageService.Hospital, false, false)));
        }

        [Fact]
        public void NoMoneyNumbersBeforeTheGameConfirmsTheBalance()
        {
            var f = new FinanceSnapshot { Balance = -5000, MonthlyCashFlow = 1000, IsBankrupt = true, DebtTotal = 10000, DebtRepaymentRate = 5, Provisional = true };
            Assert.Null(MoneyPlans.RaiseDebtRate(f));
            Assert.NotNull(MoneyPlans.RaiseDebtRate(f with { Provisional = false }));
        }
    }
}
