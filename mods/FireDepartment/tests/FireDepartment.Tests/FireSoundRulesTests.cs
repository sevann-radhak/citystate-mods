using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireSoundRulesTests
    {
        [Theory]
        [InlineData(FireCharacter.Window, 0.0, 0.4)]
        [InlineData(FireCharacter.Window, 1.0, 1.0)]
        [InlineData(FireCharacter.Roof, 0.5, 0.7)]
        [InlineData(FireCharacter.Wall, 2.0, 1.0)]
        [InlineData(FireCharacter.Industrial, -1.0, 0.4)]
        [InlineData(FireCharacter.Classic, double.NaN, 0.4)]
        [InlineData(FireCharacter.Smoulder, 1.0, 0.5)]
        [InlineData(FireCharacter.Smoulder, 0.0, 0.2)]
        public void Volume_follows_the_intensity_and_the_smoulder_is_half(FireCharacter character, double intensity, double expected)
        {
            Assert.Equal(expected, FireSoundRules.Volume(character, intensity), 9);
        }

        [Theory]
        [InlineData(FireCharacter.Wall, 0.85)]
        [InlineData(FireCharacter.Industrial, 0.85)]
        [InlineData(FireCharacter.Window, 1.0)]
        [InlineData(FireCharacter.Roof, 1.0)]
        [InlineData(FireCharacter.Smoulder, 1.0)]
        [InlineData(FireCharacter.Classic, 1.0)]
        public void Pitch_is_lower_for_wall_and_industry(FireCharacter character, double expected)
        {
            Assert.Equal(expected, FireSoundRules.Pitch(character), 9);
        }

        [Fact]
        public void Choose_takes_the_nearest_fire_within_range()
        {
            var d = new[] { 300.0, 120.0, 80.0 };
            Assert.Equal(2, FireSoundRules.Choose(d, 3, -1, 500.0));
            Assert.Equal(2, FireSoundRules.Choose(d, 3, -1, 100.0));
        }

        [Fact]
        public void Choose_returns_minus_one_when_none_is_in_range_or_count_is_zero()
        {
            var d = new[] { 300.0, 900.0 };
            Assert.Equal(-1, FireSoundRules.Choose(d, 2, -1, 200.0));
            Assert.Equal(-1, FireSoundRules.Choose(d, 0, -1, 2000.0));
            Assert.Equal(-1, FireSoundRules.Choose(new[] { double.NaN }, 1, -1, 2000.0));
        }

        [Fact]
        public void Choose_keeps_the_current_fire_while_no_other_is_nearer_than_eighty_percent()
        {
            // Current is at 100 m; another at 85 m is not below 80 m, so the current stays.
            var d = new[] { 100.0, 85.0 };
            Assert.Equal(0, FireSoundRules.Choose(d, 2, 0, 500.0));
        }

        [Fact]
        public void Choose_switches_when_another_fire_is_below_eighty_percent()
        {
            // Another at 70 m is below 80 % of 100 m: switch.
            var d = new[] { 100.0, 70.0 };
            Assert.Equal(1, FireSoundRules.Choose(d, 2, 0, 500.0));
        }

        [Fact]
        public void Choose_drops_a_current_fire_that_is_out_of_range()
        {
            var d = new[] { 600.0, 400.0 };
            Assert.Equal(1, FireSoundRules.Choose(d, 2, 0, 500.0));
            var single = new[] { 600.0 };
            Assert.Equal(-1, FireSoundRules.Choose(single, 1, 0, 500.0));
        }

        [Fact]
        public void Choose_ignores_a_current_index_outside_the_count()
        {
            var d = new[] { 200.0, 90.0 };
            Assert.Equal(1, FireSoundRules.Choose(d, 2, 5, 500.0));
        }

        [Fact]
        public void Step_moves_at_most_one_per_second_and_never_past_the_target()
        {
            Assert.Equal(0.5, FireSoundRules.Step(0.0, 1.0, 0.5), 9);
            Assert.Equal(1.0, FireSoundRules.Step(0.0, 1.0, 2.0), 9);
            Assert.Equal(0.3, FireSoundRules.Step(0.5, 0.3, 1.0), 9);
            Assert.Equal(0.0, FireSoundRules.Step(0.4, 0.0, 5.0), 9);
        }

        [Fact]
        public void Step_without_time_does_not_change_the_volume()
        {
            Assert.Equal(0.4, FireSoundRules.Step(0.4, 1.0, 0.0), 9);
            Assert.Equal(0.4, FireSoundRules.Step(0.4, 1.0, double.NaN), 9);
        }
    }
}
