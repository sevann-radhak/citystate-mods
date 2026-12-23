using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireLevelTests
    {
        private const int DrawCount = 200000;
        private const int Seed = 20260315;

        /// <summary>Dice that gives the values of a list, in order.</summary>
        private sealed class SequenceDice : IDice
        {
            private readonly Queue<double> _values;

            public SequenceDice(params double[] values)
            {
                _values = new Queue<double>(values);
            }

            public double Next()
            {
                return _values.Dequeue();
            }
        }

        [Fact]
        public void Draw_uses_two_dice_values_for_a_small_fire()
        {
            var dice = new FixedDice(0.0);
            Assert.Equal(FireLevel.Small, FireLevels.Draw(BuildingKind.Home, 2, dice));
            Assert.Equal(2, dice.Calls);
        }

        [Fact]
        public void Draw_uses_the_second_value_for_a_serious_fire()
        {
            // First value 0.45 is not below the small share: serious. Second value 0.5 is a moderate fire.
            var dice = new SequenceDice(0.45, 0.5);
            Assert.Equal(FireLevel.Moderate, FireLevels.Draw(BuildingKind.Home, 2, dice));
        }

        [Fact]
        public void Draw_gives_a_large_fire_from_a_low_second_value()
        {
            var dice = new SequenceDice(0.9, 0.1);
            Assert.Equal(FireLevel.Large, FireLevels.Draw(BuildingKind.Home, 2, dice));
        }

        [Fact]
        public void Small_share_is_045()
        {
            Assert.Equal(0.45, FireLevels.SmallShare, 12);
        }

        [Fact]
        public void Starts_per_serious_fire_is_all_fires_over_serious_ones()
        {
            Assert.True(System.Math.Abs(1.0 / 0.55 - FireLevels.StartsPerSerious) < 1e-12);
        }

        [Fact]
        public void Home_with_few_floors_has_no_extreme_fire_and_15_percent_large()
        {
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Home, 2, 0.14));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Home, 2, 0.15));
        }

        [Fact]
        public void Large_share_grows_2_percent_per_floor_above_4()
        {
            // 8 floors: 0.15 + 0.02 x 4 = 0.23
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Home, 8, 0.22));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Home, 8, 0.24));
        }

        [Fact]
        public void Large_share_is_capped_at_35_percent_for_homes()
        {
            // 30 floors: extreme 0.05 (12 or more floors), large 0.35, so large up to 0.40.
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Home, 30, 0.39));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Home, 30, 0.41));
        }

        [Fact]
        public void Factory_has_6_percent_extreme_and_15_percent_more_large()
        {
            // 2 floors: extreme 0.06, large 0.15 + 0.15 = 0.30, so large up to 0.36.
            Assert.Equal(FireLevel.Extreme, FireLevels.DrawSerious(BuildingKind.Factory, 2, 0.05));
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Factory, 2, 0.06));
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Factory, 2, 0.35));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Factory, 2, 0.37));
        }

        [Fact]
        public void Factory_large_share_is_capped_before_the_factory_extra()
        {
            // 20 floors: large = 0.35 + 0.15 = 0.50 and extreme 0.06.
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Factory, 20, 0.45));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Factory, 20, 0.57));
        }

        [Fact]
        public void Shop_adds_5_percent_large()
        {
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Shop, 2, 0.19));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Shop, 2, 0.21));
        }

        [Fact]
        public void Twelve_floors_or_more_have_5_percent_extreme()
        {
            Assert.Equal(FireLevel.Extreme, FireLevels.DrawSerious(BuildingKind.Home, 12, 0.04));
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Home, 12, 0.06));
            // 12 floors: large = 0.15 + 0.02 x 8 = 0.31, so large up to 0.36.
            Assert.Equal(FireLevel.Large, FireLevels.DrawSerious(BuildingKind.Home, 12, 0.35));
            Assert.Equal(FireLevel.Moderate, FireLevels.DrawSerious(BuildingKind.Home, 12, 0.37));
        }

        [Fact]
        public void Engines_by_level()
        {
            Assert.Equal(0, FireLevels.Engines(FireLevel.Small));
            Assert.Equal(1, FireLevels.Engines(FireLevel.Moderate));
            Assert.Equal(2, FireLevels.Engines(FireLevel.Large));
            Assert.Equal(3, FireLevels.Engines(FireLevel.Extreme));
        }

        [Fact]
        public void Ladders_by_level_and_floors()
        {
            Assert.Equal(0, FireLevels.Ladders(FireLevel.Small, 30));
            Assert.Equal(0, FireLevels.Ladders(FireLevel.Moderate, 6));
            Assert.Equal(1, FireLevels.Ladders(FireLevel.Moderate, 7));
            Assert.Equal(0, FireLevels.Ladders(FireLevel.Large, 3));
            Assert.Equal(1, FireLevels.Ladders(FireLevel.Large, 4));
            Assert.Equal(1, FireLevels.Ladders(FireLevel.Extreme, 1));
        }

        [Fact]
        public void Small_fire_takes_25_to_40_seconds()
        {
            Assert.Equal(25.0, FireLevels.SmallSeconds(new FixedDice(0.0)), 12);
            Assert.Equal(32.5, FireLevels.SmallSeconds(new FixedDice(0.5)), 12);
        }

        [Fact]
        public void Control_factor_is_needed_over_sent_clamped_from_1_to_2()
        {
            Assert.Equal(1.0, FireLevels.ControlFactor(0, 3), 12);
            Assert.Equal(1.0, FireLevels.ControlFactor(-3, 0), 12);
            Assert.Equal(1.0, FireLevels.ControlFactor(4, 4), 12);
            Assert.Equal(4.0 / 3.0, FireLevels.ControlFactor(4, 3), 12);
            Assert.Equal(2.0, FireLevels.ControlFactor(10, 2), 12);
            Assert.Equal(1.0, FireLevels.ControlFactor(1, 0), 12); // sent is taken as 1
            Assert.Equal(2.0, FireLevels.ControlFactor(3, 0), 12);
        }

        [Fact]
        public void Small_share_is_about_45_percent_over_200000_draws()
        {
            var dice = new SeededDice(Seed);
            int small = 0;
            int serious = 0;
            int large = 0;
            for (int i = 0; i < DrawCount; i++)
            {
                FireLevel level = FireLevels.Draw(BuildingKind.Home, 2, dice);
                if (level == FireLevel.Small)
                {
                    small++;
                }
                else
                {
                    serious++;
                    if (level == FireLevel.Large) large++;
                }
            }

            Near.Assert(0.45, small / (double)DrawCount, 0.01);
            Near.Assert(0.15, large / (double)serious, 0.01);
        }
    }
}
