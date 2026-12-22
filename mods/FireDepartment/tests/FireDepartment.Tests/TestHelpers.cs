using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    /// <summary>Dice that always gives the same value and counts its calls.</summary>
    internal sealed class FixedDice : IDice
    {
        private readonly double _value;

        public FixedDice(double value)
        {
            _value = value;
        }

        public int Calls { get; private set; }

        public double Next()
        {
            Calls++;
            return _value;
        }
    }

    /// <summary>Assertion helpers for doubles.</summary>
    internal static class Near
    {
        public static void Assert(double expected, double actual, double tolerance)
        {
            Xunit.Assert.True(Math.Abs(expected - actual) <= tolerance,
                $"expected {expected} (tolerance {tolerance}), got {actual}");
        }
    }
}
