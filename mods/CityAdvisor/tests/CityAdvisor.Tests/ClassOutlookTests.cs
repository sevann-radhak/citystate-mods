using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P2: the potential of each class against its people (S4).</summary>
    public class ClassOutlookTests
    {
        private static void Near(float expected, float? actual, float tolerance)
        {
            Assert.True(actual.HasValue && Math.Abs(expected - actual.Value) <= tolerance, "expected " + expected + ", got " + actual);
        }

        /// <summary>100 low homes of 100 people (wealth 30) and 50 middle homes of 100 people (wealth 50).</summary>
        internal static List<HomeWealthInput> ExampleHomes()
        {
            var homes = new List<HomeWealthInput>();
            for (int i = 0; i < 150; i++)
            {
                bool low = i < 100;
                homes.Add(new HomeWealthInput
                {
                    LotIndex = i, Class = low ? HomeClass.Low : HomeClass.Middle, Residents = 100, Occupants = 100, GameWealth = low ? 30f : 50f,
                });
            }
            return homes;
        }

        /// <summary>The potentials as the game sums them: residents × shares.</summary>
        internal static ClassPotentials PotentialsOf(IReadOnlyList<HomeWealthInput> homes, int population)
        {
            float informal = 0f, low = 0f, middle = 0f, high = 0f;
            foreach (HomeWealthInput h in homes)
            {
                var s = HomeWealth.Shares(h.GameWealth, population);
                informal += s.Informal * h.Residents;
                low += s.Low * h.Residents;
                middle += s.Middle * h.Residents;
                high += s.High * h.Residents;
            }
            return new ClassPotentials(population, informal, low, middle, high);
        }

        private static IReadOnlyList<ClassLine> Example()
        {
            List<HomeWealthInput> homes = ExampleHomes();
            return ClassMath.Evaluate(PotentialsOf(homes, 15000), new ClassNow(HomeClass.Low, 0f, 10000),
                new ClassNow(HomeClass.Middle, 0f, 5000), new ClassNow(HomeClass.High, 0f, 0), homes);
        }

        [Fact]
        public void TooManyMiddleHomesForTheWealthOfTheCity()
        {
            ClassPotentials p = PotentialsOf(ExampleHomes(), 15000);
            Near(0f, p.Informal, 1f);
            Near(13333.3f, p.Low, 1f);
            Near(1666.7f, p.Middle, 1f);
            Near(0f, p.High, 1f);

            IReadOnlyList<ClassLine> lines = Example();
            Assert.Equal(new[] { HomeClass.Low, HomeClass.Middle, HomeClass.High }, lines.Select(l => l.Class));
            Near(1f, ClassMath.Scale(p, new ClassNow(HomeClass.Low, 0f, 0), new ClassNow(HomeClass.Middle, 0f, 0), new ClassNow(HomeClass.High, 0f, 0)), 0.0001f);
            Near(-3333.3f, lines[1].Destination, 2f);
            Near(-20f, lines[1].DailyStep, 0.1f);
            Near(3333.3f, lines[0].Destination, 2f);
            Near(0.3333f, lines[1].JustifiedShare, 0.001f);
            Assert.Null(lines[0].DaysToDowngrade);
        }

        [Fact]
        public void TheDaysToALimitFollowTheDailyMove()
        {
            Near(10.3f, ClassMath.DaysTo(0f, -3335f, -200f), 0.1f);
            Near(59.2f, ClassMath.DaysTo(0f, -3335f, -1000f), 0.1f);
            Near(0f, ClassMath.DaysTo(-300f, -3335f, -200f), 0f);
            Assert.Null(ClassMath.DaysTo(0f, 500f, -200f));
            Near(33.7f, ClassMath.DaysTo(-10f, -500f, -100f), 0.1f);
        }

        [Fact]
        public void WithEnoughPotentialTheThreeClassesAreStable()
        {
            HomeWealthInput[] homes =
            {
                new() { LotIndex = 1, Class = HomeClass.Low, Residents = 50, Occupants = 50, GameWealth = 30f },
                new() { LotIndex = 2, Class = HomeClass.Middle, Residents = 50, Occupants = 50, GameWealth = 60f },
                new() { LotIndex = 3, Class = HomeClass.High, Residents = 50, Occupants = 50, GameWealth = 95f },
            };
            IReadOnlyList<ClassLine> lines = ClassMath.Evaluate(new ClassPotentials(3000, 0f, 1000f, 1000f, 1000f),
                new ClassNow(HomeClass.Low, 0f, 1000), new ClassNow(HomeClass.Middle, 0f, 900), new ClassNow(HomeClass.High, 0f, 800), homes);
            Assert.All(lines, l => Assert.Equal(ClassState.Stable, l.State));
        }

        [Theory]
        [InlineData(HomeClass.Middle, -150f, -150f, 120, null, ClassState.DowngradeRisk)]
        [InlineData(HomeClass.Middle, -200f, -200f, 120, 120, ClassState.AbandonRisk)]
        [InlineData(HomeClass.Low, -10f, -500f, 40, 40, ClassState.AbandonRisk)]
        [InlineData(HomeClass.Middle, -10f, -50f, 120, null, ClassState.Falling)]
        [InlineData(HomeClass.Middle, 5f, 5f, null, null, ClassState.Stable)]
        public void TheStateIsTheFirstThatApplies(HomeClass c, float demand, float destination, int? smallest, int? smallestNoDown, ClassState state)
        {
            Assert.Equal(state, ClassMath.StateOf(c, demand, destination, smallest, smallestNoDown));
        }

        [Fact]
        public void TheFiveWeakestHomesAreFirstToFall()
        {
            float[] wealth = { 55f, 41f, 48f, 41f, 60f, 70f, 44f };
            List<HomeWealthInput> homes = wealth.Select((w, i) => new HomeWealthInput
            {
                LotIndex = 10 + i, Class = HomeClass.Middle, Residents = 10, Occupants = 10, GameWealth = w,
            }).ToList();
            homes.Reverse();   // The order of the list does not matter
            ClassLine middle = ClassMath.Evaluate(PotentialsOf(homes, 1000), new ClassNow(HomeClass.Low, 0f, 0),
                new ClassNow(HomeClass.Middle, 0f, 70), new ClassNow(HomeClass.High, 0f, 0), homes)[1];
            Assert.Equal(new[] { 11, 13, 16, 12, 10 }, middle.FirstToFall.Select(h => h.LotIndex));
        }

        [Fact]
        public void WithoutPotentialThereIsNoOutlook()
        {
            ClassNow low = new(HomeClass.Low, 0f, 0), middle = new(HomeClass.Middle, 0f, 0), high = new(HomeClass.High, 0f, 0);
            ClassPotentials none = new(0, 0f, 0f, 0f, 0f);
            Assert.Null(ClassMath.Scale(none, low, middle, high));
            Assert.Null(ClassMath.Evaluate(none, low, middle, high, new HomeWealthInput[0]));
            Assert.Null(ClassMath.Evaluate(null, low, middle, high, new HomeWealthInput[0]));
        }

        // ---------- 1.3.2 F6: the migration in the outlook ----------

        [Fact]
        public void LowMigrationIsTheBaseTimesTheUnemploymentFactorTimesTheShare()
        {
            // 1 000 residents: base 3; 0 % unemployment: factor 4; QoL 50: no change; Low share lerp(1, 0.8, 0.5) = 0.9.
            Near(10.8f, ClassMath.Migration(HomeClass.Low, 1000, 0f, 50f), 0.01f);
        }

        [Fact]
        public void MigrationBaseReachesNineAtTwoHundredThousandResidents()
        {
            // 200 000 residents: base 9; 3 % unemployment: factor 3; Low share 0.9 at QoL 50.
            Near(24.3f, ClassMath.Migration(HomeClass.Low, 200000, 3f, 50f), 0.01f);
        }

        [Fact]
        public void MiddleMigrationIsMoreWithBetterQualityOfLife()
        {
            // Product 3 x 4 = 12, QoL multiplier 1 + 50/100 = 1.5 (positive product) -> 18; Middle share lerp(0, 0.2, 1) = 0.2 -> 3.6.
            Near(3.6f, ClassMath.Migration(HomeClass.Middle, 1000, 0f, 100f), 0.01f);
        }

        [Fact]
        public void HighIncomeHasNoMigration()
        {
            Assert.Equal(0f, ClassMath.Migration(HomeClass.High, 50000, 0f, 80f));
        }

        [Fact]
        public void SmallCityFloorKeepsTheFactorAtLeastPointThree()
        {
            // 1 500 residents: the factor is at least 0.3, so the product stays 0.9 at 0 % in a 40 % city.
            Near(0.81f, ClassMath.Migration(HomeClass.Low, 1500, 40f, 50f), 0.01f);
        }

        [Fact]
        public void HighUnemploymentMigrationIsNegative()
        {
            Assert.True(ClassMath.Migration(HomeClass.Middle, 8000, 40f, 50f) < 0f);
        }

        [Fact]
        public void MiddleClassWithMigrationAndNoRiskInTheExampleOfTheSpec()
        {
            // 3 600 residents, 8 % unemployment, QoL 50: the migration is positive; a destination of -50 is no risk.
            Assert.True(ClassMath.Migration(HomeClass.Middle, 3600, 8f, 50f) > 0f);
            ClassState state = ClassMath.StateOf(HomeClass.Middle, 0f, -50f, 100, null);
            Assert.NotEqual(ClassState.DowngradeRisk, state);
            Assert.NotEqual(ClassState.AbandonRisk, state);
        }

        [Fact]
        public void MigrationIsAddedToTheDestinationPerDailyRate()
        {
            var p = new ClassPotentials(1000, 0f, 0f, 0f, 0f);
            var now = new ClassNow(HomeClass.Low, 0f, 0);
            Near(0.6f / ClassMath.DailyRate, ClassMath.Destination(p, now, 1f, 0.6f), 0.01f);
        }

        [Fact]
        public void WithoutMigrationTheDestinationIsAsBefore()
        {
            var p = new ClassPotentials(1000, 0f, 0f, 0f, 0f);
            var now = new ClassNow(HomeClass.Low, 0f, 0);
            Assert.Equal(ClassMath.Destination(p, now, 1f), ClassMath.Destination(p, now, 1f, 0f));
        }

        [Fact]
        public void HighUnemploymentMakesTheMiddleClassMoreAtRisk()
        {
            var p = new ClassPotentials(3600, 0f, 0f, 0f, 0f);
            var now = new ClassNow(HomeClass.Middle, 0f, 0);
            float calm = ClassMath.Destination(p, now, 1f, 0f);
            float bad = ClassMath.Destination(p, now, 1f, ClassMath.Migration(HomeClass.Middle, 8000, 40f, 50f));
            Assert.Equal(ClassState.Stable, ClassMath.StateOf(HomeClass.Middle, 0f, calm, 100, null));
            Assert.Equal(ClassState.DowngradeRisk, ClassMath.StateOf(HomeClass.Middle, 0f, bad, 100, null));
        }
    }
}
