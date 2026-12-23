using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class PressureTests
    {
        private const int SimulationMonths = 5000;
        private const int Seed = 20260401;
        private const double Tolerance = 1e-9;

        [Fact]
        public void Starts_at_1()
        {
            Assert.Equal(1.0, new Pressure().Value);
        }

        [Fact]
        public void Month_without_losses_moves_toward_1_4()
        {
            // Noise 0 with dice 0.5: 0.6 x 1 + 0.4 x 1.4 = 1.16
            var p = new Pressure();
            p.Month(0, new FixedDice(0.5));
            Near.Assert(1.16, p.Value, Tolerance);
        }

        [Fact]
        public void Month_with_one_loss_moves_toward_1()
        {
            var p = new Pressure();
            p.Month(1, new FixedDice(0.5));
            Near.Assert(1.0, p.Value, Tolerance);
        }

        [Fact]
        public void Month_with_two_or_more_losses_moves_toward_0_6()
        {
            var p = new Pressure();
            p.Month(2, new FixedDice(0.5));
            Near.Assert(0.84, p.Value, Tolerance);

            var q = new Pressure();
            q.Month(5, new FixedDice(0.5));
            Near.Assert(0.84, q.Value, Tolerance);
        }

        [Fact]
        public void Noise_moves_the_value_by_minus_0_35_to_plus_0_35()
        {
            var low = new Pressure();
            low.Month(0, new FixedDice(0.0));
            Near.Assert(1.16 - 0.35, low.Value, Tolerance);

            var high = new Pressure();
            high.Month(0, new FixedDice(1.0));
            Near.Assert(1.16 + 0.35, high.Value, Tolerance);
        }

        [Fact]
        public void Each_month_uses_exactly_one_dice_value()
        {
            var dice = new FixedDice(0.3);
            var p = new Pressure();
            p.Month(0, dice);
            p.Month(3, dice);
            Assert.Equal(2, dice.Calls);
        }

        [Fact]
        public void Value_is_clamped_to_the_maximum()
        {
            var p = new Pressure();
            p.Load(2.0);
            p.Month(0, new FixedDice(1.0));
            Assert.Equal(Pressure.Max, p.Value);
        }

        [Fact]
        public void Value_is_clamped_to_the_minimum()
        {
            var p = new Pressure();
            p.Load(0.5);
            p.Month(5, new FixedDice(0.0));
            Assert.Equal(Pressure.Min, p.Value);
        }

        [Fact]
        public void Limits_are_half_and_two()
        {
            Assert.Equal(0.5, Pressure.Min);
            Assert.Equal(2.0, Pressure.Max);
        }

        [Fact]
        public void Load_keeps_a_normal_value()
        {
            var p = new Pressure();
            p.Load(1.5);
            Assert.Equal(1.5, p.Value);
        }

        [Fact]
        public void Load_clamps_values_outside_the_limits()
        {
            var p = new Pressure();
            p.Load(5.0);
            Assert.Equal(Pressure.Max, p.Value);
            p.Load(0.1);
            Assert.Equal(Pressure.Min, p.Value);
        }

        [Fact]
        public void Load_of_nan_or_infinity_gives_1()
        {
            var p = new Pressure();
            p.Load(1.8);
            p.Load(double.NaN);
            Assert.Equal(1.0, p.Value);
            p.Load(1.8);
            p.Load(double.PositiveInfinity);
            Assert.Equal(1.0, p.Value);
            p.Load(double.NegativeInfinity);
            Assert.Equal(1.0, p.Value);
        }

        [Fact]
        public void Without_losses_the_value_stays_in_limits_and_its_mean_is_between_1_2_and_1_6()
        {
            var p = new Pressure();
            var dice = new SeededDice(Seed);
            double sum = 0.0;
            for (int month = 0; month < SimulationMonths; month++)
            {
                p.Month(0, dice);
                Assert.True(p.Value >= Pressure.Min && p.Value <= Pressure.Max);
                sum += p.Value;
            }

            double mean = sum / SimulationMonths;
            Assert.True(mean > 1.2 && mean < 1.6, $"mean {mean}");
        }
    }
}
