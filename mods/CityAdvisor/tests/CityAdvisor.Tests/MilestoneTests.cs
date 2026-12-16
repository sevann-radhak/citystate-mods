using System.Globalization;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.1.0: goals of the next star, the pulse catalogue and the "helps the star" tag.</summary>
    public class MilestoneTests
    {
        private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

        private static MilestoneGoalView Goal(string label, bool met = false) =>
            new() { LabelKey = label, AdviceKey = "x", Value = 1f, Target = 2f, Unit = "", Met = met };

        private static MilestoneSnapshot Stars(bool cheated = false, int stars = 2, params MilestoneGoalView[] goals) =>
            new() { Stars = stars, Cheated = cheated, Goals = goals };

        private static Advice Card(Category category, Severity severity, string id = "x", bool anyCategory = false) =>
            new() { Id = id, Category = category, Severity = severity, AnyCategory = anyCategory };

        // ---------- Format ----------

        [Theory]
        [InlineData(12.34f, "%", "12.3 %")]
        [InlineData(7.9f, "#", "#7")]
        [InlineData(2000f, "", "2,000")]
        public void ValuesAreShownAsTheGameShowsThem(float value, string unit, string expected)
        {
            Assert.Equal(expected, MilestoneRules.Format(value, unit, En));
        }

        // ---------- History variables ----------

        [Theory]
        [InlineData("ms_unemployment", new[] { 42 })]
        [InlineData("ms_utilities", new[] { 27, 28 })]
        [InlineData("ms_education60", new[] { 0 })]
        [InlineData("ms_education90", new[] { 0 })]
        [InlineData("ms_health50", new[] { 15 })]
        [InlineData("ms_debt", new[] { 37 })]
        [InlineData("ms_qol70", new[] { 14 })]
        [InlineData("ms_qol90", new[] { 14 })]
        [InlineData("ms_traffic", new[] { 31 })]
        [InlineData("ms_pop2k", new int[0])]
        public void EachGoalHasItsHistoryVariable(string label, int[] expected)
        {
            Assert.Equal(expected, MilestoneRules.HistoryVariables(label));
        }

        // ---------- Helps the star ----------

        [Fact]
        public void AnEducationWarningHelpsAnUnmetEducationGoal()
        {
            MilestoneSnapshot s = Stars(goals: Goal("ms_education60"));

            Assert.True(MilestoneRules.HelpsStar(s, Card(Category.Education, Severity.Warning)));
            Assert.True(MilestoneRules.HelpsStar(s, Card(Category.Education, Severity.Critical)));
        }

        [Fact]
        public void AWatchCardDoesNotHelpTheStar()
        {
            Assert.False(MilestoneRules.HelpsStar(Stars(goals: Goal("ms_education60")), Card(Category.Education, Severity.Watch)));
        }

        [Fact]
        public void AMetGoalOrAnotherCategoryDoesNotHelp()
        {
            Assert.False(MilestoneRules.HelpsStar(Stars(goals: Goal("ms_education60", met: true)), Card(Category.Education, Severity.Warning)));
            Assert.False(MilestoneRules.HelpsStar(Stars(goals: Goal("ms_education60")), Card(Category.Health, Severity.Warning)));
        }

        [Fact]
        public void CheatsOrAllStarsMeanNoHelp()
        {
            Assert.False(MilestoneRules.HelpsStar(Stars(cheated: true, goals: Goal("ms_education60")), Card(Category.Education, Severity.Warning)));
            Assert.False(MilestoneRules.HelpsStar(Stars(stars: 5, goals: Goal("ms_education60")), Card(Category.Education, Severity.Warning)));
            Assert.Empty(MilestoneRules.HelpedCategories(Stars(cheated: true, goals: Goal("ms_education60"))));
        }

        [Fact]
        public void TheDebtGoalIsHelpedByTheFinanceCards()
        {
            MilestoneSnapshot s = Stars(goals: Goal("ms_debt"));

            Assert.True(MilestoneRules.HelpsStar(s, Card(Category.Education, Severity.Warning, "finance|debt", anyCategory: true)));
            Assert.False(MilestoneRules.HelpsStar(Stars(goals: Goal("ms_debt", met: true)), Card(Category.Education, Severity.Warning, "finance|debt", true)));
        }

        [Fact]
        public void TheGoalsMapToTheirCategories()
        {
            var categories = MilestoneRules.HelpedCategories(Stars(goals: new[] { Goal("ms_utilities"), Goal("ms_health50"), Goal("ms_traffic"), Goal("ms_schools") }));

            Assert.Equal(new[] { Category.Education, Category.Health, Category.Energy, Category.Water, Category.Transport }.OrderBy(c => c),
                categories.OrderBy(c => c));
        }

        // ---------- Pulse ----------

        [Fact]
        public void TheWeakestPartIsTheLowestOne()
        {
            PulseCatalog.Indicator infrastructure = PulseCatalog.Indicators.Single(i => i.NameKey == "infrast");
            float[] values = new float[69];
            values[27] = 90f;
            values[28] = 40f;
            values[29] = 70f;
            values[30] = 55f;
            values[31] = 80f;

            var weakest = PulseCatalog.Weakest(infrastructure.Parts, values);

            Assert.Equal("wat", weakest.Value.Part.Key);
            Assert.Equal(40f, weakest.Value.Value);
        }

        [Fact]
        public void PartsOutsideTheArrayAreIgnored()
        {
            PulseCatalog.Indicator education = PulseCatalog.Indicators.Single(i => i.NameKey == "edulvl");

            var weakest = PulseCatalog.Weakest(education.Parts, new float[3]);   // Only variables 1 and 2 exist

            Assert.Equal("elemqual", weakest.Value.Part.Key);
            Assert.Null(PulseCatalog.Weakest(education.Parts, null));
        }

        [Fact]
        public void TheCatalogHasTheSixIndicators()
        {
            Assert.Equal(new[] { 0, 8, 14, 21, 26, 33 }, PulseCatalog.Indicators.Select(i => i.Variable));
        }
    }
}
