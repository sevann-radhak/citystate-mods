using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0 P7: the housing brake of a class and the text of the upper-class goal.</summary>
    public class V130P7Tests
    {
        private static MilestoneGoalView Goal(string label) => new MilestoneGoalView { LabelKey = label, Target = 10f, AtMost = true, Met = false, Value = 15f, Unit = "%" };

        private static ClassStats Stats(float? rent, float? land = null, float? building = null) =>
            new ClassStats(10000, 80, 50f, 0, 80f, 10f, 10f, 60f, 5f) { AvgPropertyRent = rent, AvgLandAffordable = land, AvgBuildingAffordable = building };

        private static CoachInputs Inputs(ClassStats middle) => new CoachInputs(null, new CityEconomy(null, middle, null, new List<SchoolStats>(), 8f, 0f, 0f), null, null);

        [Fact]
        public void ARentOf40GivesAHousingBrakeOf18Points()
        {
            // 0.3 x (100 - 40) = 18. Productivity 80 (8.4), health 10 (7) and commute 5 are smaller, so housing is in the top three.
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_upper20"), Inputs(Stats(40f, 30f, 60f)));

            CoachStep housing = Assert.Single(steps, s => s.Key == CoachKeys.ClassHousing);
            Assert.Equal(18, housing.Args[0]);
            Assert.IsType<TextRef>(housing.Args[1]);
        }

        [Fact]
        public void WithoutARentNoHousingBrakeIsShown()
        {
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_upper20"), Inputs(Stats(null)));

            Assert.DoesNotContain(steps, s => s.Key == CoachKeys.ClassHousing);
        }

        [Fact]
        public void TheUpperClassGoalTellsTheMiddleIncomeTax()
        {
            Assert.Contains(GoalCoach.Plan(Goal("ms_upper20"), Inputs(Stats(null))), s => s.Key == CoachKeys.ClassUpperTax);
            Assert.DoesNotContain(GoalCoach.Plan(Goal("ms_middle"), Inputs(Stats(null))), s => s.Key == CoachKeys.ClassUpperTax);
        }
    }
}
