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
    /// <summary>1.3.0: "1 point" and not "1 points", and the note when no service can have a 400 m ring.</summary>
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
        public void TheRingNoteShowsOnlyWhenEveryServiceWithARingIsClosed()
        {
            BuildingReport closed = Building(CoverageService.Hospital, false);
            BuildingReport open = Building(CoverageService.Elementary, true);
            BuildingReport power = Building(null, true);

            Assert.True(RingRules.AllClosed(new[] { closed, power }));
            Assert.False(RingRules.AllClosed(new[] { closed, open }));
            Assert.False(RingRules.AllClosed(new[] { power }));
            Assert.False(RingRules.AllClosed(new[] { Building(CoverageService.Hospital, false, false) }));
            Assert.False(RingRules.AllClosed(new List<BuildingReport>()));
            Assert.True(RingRules.HasRing(open));
            Assert.False(RingRules.HasRing(closed));
            Assert.False(RingRules.HasRing(power));
        }
    }
}
