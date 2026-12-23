using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ValueLossTests
    {
        [Fact]
        public void Fade_is_a_straight_line_to_zero_at_12_months()
        {
            Assert.Equal(10.0, ValueLoss.Fade(10.0, 0), 12);
            Assert.Equal(5.0, ValueLoss.Fade(10.0, 6), 12);
            Assert.Equal(4.0 * 9.0 / 12.0, ValueLoss.Fade(4.0, 3), 12);
        }

        [Fact]
        public void Fade_is_zero_from_12_months_on()
        {
            Assert.Equal(0.0, ValueLoss.Fade(10.0, 12), 12);
            Assert.Equal(0.0, ValueLoss.Fade(10.0, 13), 12);
        }

        [Fact]
        public void Fade_of_negative_months_is_zero()
        {
            Assert.Equal(0.0, ValueLoss.Fade(10.0, -1), 12);
        }

        [Fact]
        public void Sum_of_nothing_is_zero()
        {
            Assert.Equal(0.0, ValueLoss.Sum(new List<double>()), 12);
            Assert.Equal(0.0, ValueLoss.Sum(null), 12);
        }

        [Fact]
        public void Sum_adds_the_parts()
        {
            Assert.Equal(10.0, ValueLoss.Sum(new[] { 10.0 }), 12);
            Assert.Equal(12.0, ValueLoss.Sum(new[] { 5.0, 6.0, 1.0 }), 12);
        }

        [Fact]
        public void Sum_is_at_most_12()
        {
            Assert.Equal(12.0, ValueLoss.Sum(new[] { 10.0, 4.0, 3.0 }), 12);
        }

        [Fact]
        public void Sum_ignores_negative_nan_and_infinite_parts()
        {
            double[] parts = { 3.0, -2.0, double.NaN, double.PositiveInfinity, 4.0, double.NegativeInfinity };
            Assert.Equal(7.0, ValueLoss.Sum(parts), 12);
            Assert.Equal(0.0, ValueLoss.Sum(new[] { -5.0 }), 12);
        }

        [Fact]
        public void Constants_match_the_limits_of_the_points()
        {
            Assert.Equal(12, ValueLoss.Months);
            Assert.Equal(12.0, ValueLoss.Most, 12);
        }
    }
}
