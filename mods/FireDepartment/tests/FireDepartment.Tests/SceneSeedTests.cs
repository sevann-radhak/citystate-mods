using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SceneSeedTests
    {
        [Fact]
        public void SameFactsGiveSameSeed()
        {
            Assert.Equal(SceneSeed.Of(12, 6, 60.0), SceneSeed.Of(12, 6, 60.0));
        }

        [Fact]
        public void NeighbouringLimitsGiveDifferentSeeds()
        {
            var seen = new HashSet<uint>();
            for (int i = 0; i < 1000; i++)
            {
                seen.Add(SceneSeed.Of(7, 6, 60.0 + i * 0.1));
            }
            Assert.Equal(1000, seen.Count);
        }

        [Fact]
        public void NeighbouringLotsGiveDifferentSeeds()
        {
            var seen = new HashSet<uint>();
            for (int i = 0; i < 1000; i++)
            {
                seen.Add(SceneSeed.Of(i, 6, 60.0));
            }
            Assert.Equal(1000, seen.Count);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(-5.0)]
        public void BadLimitCountsAsZero(double limit)
        {
            Assert.Equal(SceneSeed.Of(3, 4, 0.0), SceneSeed.Of(3, 4, limit));
        }

        [Fact]
        public void LimitAboveMaximumCountsAsMaximum()
        {
            Assert.Equal(SceneSeed.Of(3, 4, 100000.0), SceneSeed.Of(3, 4, 1.0e9));
        }

        [Fact]
        public void DiceValuesAreInRangeWithMeanNearHalf()
        {
            var dice = new SceneDice(12345, SceneSeed.CharacterStream);
            double sum = 0.0;
            const int count = 10000;
            for (int i = 0; i < count; i++)
            {
                double value = dice.Next();
                Assert.InRange(value, 0.0, 0.99999999999);
                sum += value;
            }
            double mean = sum / count;
            Assert.InRange(mean, 0.48, 0.52);
        }

        [Fact]
        public void TwoStreamsOfOneSeedDiffer()
        {
            double first = new SceneDice(12345, SceneSeed.CharacterStream).Next();
            double other = new SceneDice(12345, SceneSeed.PlacesStream).Next();
            Assert.NotEqual(first, other);
        }

        [Fact]
        public void FirstValuesAreFixed()
        {
            // Guard: a later change of the generator must be noticed. Values taken from the first run.
            var dice = new SceneDice(12345, SceneSeed.CharacterStream);
            double[] expected = { 0.9492026243824512, 0.024923695484176278, 0.8106488443445414 };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], dice.Next(), 12);
            }
        }
    }
}
