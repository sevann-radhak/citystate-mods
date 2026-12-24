using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateDrillTests
    {
        private const int Month = 40;
        private const int Day = 12;

        private static ActiveFire RealFire(int lot) =>
            new ActiveFire(lot, 3.5f, -7.25f, 40, 4, FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None));

        private static ActiveFire DrillFire(int lot) =>
            new ActiveFire(lot, 1f, 2f, 40, 4, Drills.Forecast(FireRules.Forecast(0.0, 55.0, 2, 100.0, NoCover.None)))
                .With(FireLevel.Large, 1, Array.Empty<Crew>(), false).AsDrill();

        [Fact]
        public void A_drill_is_left_out_of_the_saved_file_and_the_real_fires_stay()
        {
            var state = new FireState();
            state.Active.Add(DrillFire(99));
            state.Active.Add(RealFire(12));
            state.Active.Add(DrillFire(98));

            string text = state.ToJson(Month, Day);
            FireState read = FireState.FromJson(text, Month, Day, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Single(read.Active);
            Assert.Equal(12, read.Active[0].LotIndex);
            Assert.False(read.Active[0].Drill);
        }

        [Fact]
        public void A_file_with_only_a_drill_has_no_active_fire()
        {
            var state = new FireState();
            state.Active.Add(DrillFire(99));

            FireState read = FireState.FromJson(state.ToJson(Month, Day), Month, Day, out _);

            Assert.Empty(read.Active);
        }

        [Fact]
        public void The_file_format_does_not_change()
        {
            Assert.Equal(1, FireState.Format);
        }
    }
}
