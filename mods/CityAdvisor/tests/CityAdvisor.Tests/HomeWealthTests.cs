using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P1: the wealth of a home in five rows, its thresholds and its causes (S1 to S3).</summary>
    public class HomeWealthTests
    {
        private const float Tolerance = 0.01f;

        private static void Near(float expected, float actual, float tolerance = Tolerance)
        {
            Assert.True(Math.Abs(expected - actual) <= tolerance, "expected " + expected + ", got " + actual);
        }

        private static HomeWealthInput Home(HomeClass c, float p, float t, float pr, float hv, int s, float cs, float h)
        {
            return new HomeWealthInput
            {
                Class = c, Productivity = p, TaxScore = t, PropertyRent = pr, HomeValue = hv, Health = s, CommuteSeconds = cs, HealthcareCost = h,
            };
        }

        // ---------- S1: the rows ----------

        private static readonly (HomeWealthInput Home, float Wealth, float[] Rows)[] Cases =
        {
            (Home(HomeClass.Low, 60f, 60f, 70f, 30f, 80, 300f, 3.72f), 41.596f, new[] { 25.2f, -2.604f, 19f, 0f, 0f }),
            (Home(HomeClass.Low, 60f, 60f, 13.6f, 65f, 80, 300f, 4f), 27.98f, new[] { 25.2f, -2.8f, 5.58f, 0f, 0f }),
            (Home(HomeClass.Low, 0f, 60f, 70f, 30f, 80, 300f, 4f), 19f, new[] { 0f, 0f, 19f, 0f, 0f }),
            (Home(HomeClass.Middle, 80f, 60f, 67f, 40f, 90, 300f, 1.577f), 51.596f, new[] { 33.6f, -1.104f, 19.1f, 0f, 0f }),
            (Home(HomeClass.Middle, 92f, 77.3f, 64f, 80f, 100, 300f, 0f), 71.981f, new[] { 38.64f, 0f, 22.2f, 11.141f, 0f }),
            (Home(HomeClass.Low, 50f, 60f, 60f, 40f, 50, 1200f, 10f), 16f, new[] { 21f, -7f, 17f, 0f, -15f }),
            (Home(HomeClass.Low, 10f, 60f, 20f, 40f, 0, 2400f, 20f), 0f, new[] { 4.2f, -4.2f, 5f, 0f, -30f }),
            (Home(HomeClass.Low, 40f, 40f, 50f, 50f, 60, 300f, 8f), 20.6f, new[] { 16.8f, -5.6f, 15f, -5.6f, 0f }),
        };

        public static IEnumerable<object[]> CaseNumbers => Enumerable.Range(1, Cases.Length).Select(n => new object[] { n });

        [Theory]
        [MemberData(nameof(CaseNumbers))]
        public void TheWealthAndItsRowsMatchTheGameFormula(int number)
        {
            var (home, wealth, rows) = Cases[number - 1];
            Near(wealth, HomeWealth.Wealth(home));
            IReadOnlyList<WealthPart> parts = HomeWealth.Parts(home);
            Assert.Equal(new[] { WealthRow.Jobs, WealthRow.Health, WealthRow.Housing, WealthRow.Taxes, WealthRow.Commute }, parts.Select(x => x.Row));
            for (int i = 0; i < rows.Length; i++)
            {
                Near(rows[i], parts[i].Points);
            }
        }

        [Theory]
        [MemberData(nameof(CaseNumbers))]
        public void TheHealthcareCostMatchesTheGameFormula(int number)
        {
            HomeWealthInput h = Cases[number - 1].Home;
            Near(h.HealthcareCost, HomeWealth.HealthcareCostOf(h.Productivity, h.TaxScore, h.PropertyRent, h.HomeValue, h.Health, 1000));
        }

        /// <summary>Game 2.1, by hand: wealth before health 80 gives middle 0.5 and high 0.5, so health 50 costs 0.5 x 0.5 x 10.</summary>
        [Fact]
        public void TheHealthcareCostOfARichHomeUsesTheSharesOfGame21()
        {
            // (100 x 0.6 + 100 x (80 - 60) / 100) x 0.7 = 56; rent 80 x 0.3 = 24; home value 50: 0.
            Near(2.5f, HomeWealth.HealthcareCostOf(100f, 80f, 80f, 50f, 50, 6000));
        }

        [Fact]
        public void TheInformalShareCountsInTheHealthcareCost()
        {
            Near(20f, HomeWealth.HealthcareCostOf(0f, 60f, 0f, 0f, 0, 6000));
        }

        [Fact]
        public void ANeutralTaxScoreGivesNoPoints()
        {
            Assert.Equal(0f, HomeWealth.TaxPoints(80f, 60f));
        }

        [Fact]
        public void WithoutProductivityJobsAndHealthAreZero()
        {
            IReadOnlyList<WealthPart> parts = HomeWealth.Parts(Cases[2].Home);
            Assert.Equal(0f, parts[0].Points);
            Assert.Equal(0f, parts[1].Points);
        }

        [Theory]
        [InlineData(6, WealthRow.Jobs)]
        [InlineData(2, WealthRow.Housing)]
        [InlineData(1, WealthRow.Jobs)]   // A tie of jobs and taxes (16.8): the first one
        [InlineData(5, WealthRow.Taxes)]
        public void TheMainBrakeIsTheRowWithTheMostToWin(int number, WealthRow row)
        {
            Assert.Equal(row, HomeWealth.MainBrake(Cases[number - 1].Home));
        }

        [Theory]
        [InlineData(45f, 1000, 0f, 0.8333f, 0.1667f, 0f)]
        [InlineData(70f, 1000, 0f, 0f, 1f, 0f)]
        [InlineData(75f, 1000, 0f, 0f, 0.75f, 0.25f)]
        [InlineData(85f, 1000, 0f, 0f, 0.25f, 0.75f)]   // Game 2.1: 15 / 20. Until game 2.0: 15 / 30
        [InlineData(90f, 1000, 0f, 0f, 0f, 1f)]
        [InlineData(100f, 1000, 0f, 0f, 0f, 1f)]
        [InlineData(5f, 6000, 0.5f, 0.5f, 0f, 0f)]
        public void TheSharesMatchTheGame(float wealth, int population, float informal, float low, float middle, float high)
        {
            var s = HomeWealth.Shares(wealth, population);
            Near(informal, s.Informal, 0.001f);
            Near(low, s.Low, 0.001f);
            Near(middle, s.Middle, 0.001f);
            Near(high, s.High, 0.001f);
        }

        // ---------- S2: the thresholds ----------

        [Theory]
        [InlineData(HomeClass.Low, 40.6f, false)]
        [InlineData(HomeClass.Low, 41.0f, true)]
        [InlineData(HomeClass.Middle, 70.99f, false)]
        [InlineData(HomeClass.Middle, 71f, true)]
        [InlineData(HomeClass.High, 99f, false)]
        public void AHomeIsReadyToMoveUpOnlyFromTheWholePoint(HomeClass c, float wealth, bool ready)
        {
            Assert.Equal(ready, HomeWealth.ReadyToMoveUp(c, wealth));
        }

        [Fact]
        public void ThePointsToTheThresholdsAreCounted()
        {
            Assert.Equal(6f, HomeWealth.PointsToMoveUp(HomeClass.Low, 35f));
            Assert.Equal(0f, HomeWealth.PointsToMoveUp(HomeClass.Low, 45f));
            Assert.Null(HomeWealth.PointsToMoveUp(HomeClass.High, 80f));
            Assert.Equal(12f, HomeWealth.PointsAboveFloor(HomeClass.Middle, 52f));
            Assert.Equal(-2f, HomeWealth.PointsAboveFloor(HomeClass.Middle, 38f));
            Assert.Null(HomeWealth.PointsAboveFloor(HomeClass.Low, 30f));
        }

        /// <summary>Economy.GetEstateWealthRange: LC 10 to 40, MC 40 to 70, UC 70 to 100 (design 2.3).</summary>
        [Fact]
        public void TheClassRangesOfTheGameMatchTheLimits()
        {
            Assert.True(HomeWealth.RangesMatch(40f, 40f, 70f, 70f));
            Assert.False(HomeWealth.RangesMatch(45f, 40f, 70f, 70f));
            Assert.False(HomeWealth.RangesMatch(40f, 45f, 70f, 70f));
            Assert.False(HomeWealth.RangesMatch(40f, 40f, 75f, 70f));
            Assert.False(HomeWealth.RangesMatch(40f, 40f, 70f, 75f));
            Assert.Null(HomeWealth.RangesMatch(float.NaN, 40f, 70f, 70f));
        }

        [Fact]
        public void TheOwnClassShareIsTheShareOfTheHomesClass()
        {
            Near(0.3333f, HomeWealth.OwnClassShare(HomeClass.Middle, 50f, 1000), 0.001f);
        }

        // ---------- S3: the causes ----------

        [Fact]
        public void WorkersWithoutAJobAreTheCause()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Workers = 100, Employed = 50, Productivity = 40f });
            Near(0.5f, c.EmployedShare);
            Near(80f, c.JobProductivity);
            Near(21f, c.UnemployedPoints);
            Near(4.2f, c.WeakJobsPoints);
            Near(25.2f, c.UnemployedPoints + c.WeakJobsPoints);   // 42 - 0.42 P
            Assert.Equal(JobsCause.Unemployed, c.Jobs);
        }

        [Fact]
        public void WeakJobsAreTheCauseWhenAllWork()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Workers = 100, Employed = 100, Productivity = 55f });
            Near(0f, c.UnemployedPoints);
            Near(18.9f, c.WeakJobsPoints);
            Assert.Equal(JobsCause.LowJobProductivity, c.Jobs);
        }

        [Fact]
        public void AHomeWithoutWorkersSaysSo()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Workers = 0, Productivity = 0f });
            Assert.Equal(JobsCause.NoWorkers, c.Jobs);
            Near(42f, c.UnemployedPoints);
        }

        [Fact]
        public void PerfectJobsHaveNoCause()
        {
            Assert.Equal(JobsCause.None, HomeWealth.Causes(new HomeWealthInput { Workers = 10, Employed = 10, Productivity = 100f }).Jobs);
        }

        [Fact]
        public void ExpensiveLandIsTheCauseOfALowHome()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Class = HomeClass.Low, LandAffordable = 20f, BuildingAffordable = 30f, Floors = 12 });
            Near(12f, c.LandPoints);
            Near(1.44f, c.FloorsPoints);
            Near(6.96f, c.ShapePoints);
            Near(0f, c.GaragePoints);
            Assert.False(c.ShapeIsGuess);
            Assert.Equal(HousingCause.Land, c.Housing);
        }

        [Fact]
        public void TheGarageIsTheCauseOfALowHomeWithOne()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Class = HomeClass.Low, LandAffordable = 100f, BuildingAffordable = 0f, Floors = 20, Garage = true });
            Near(5.4f, c.GaragePoints);
            Near(2.4f, c.FloorsPoints);
            Near(4.2f, c.ShapePoints);
            Assert.True(c.ShapeIsGuess);
            Assert.Equal(HousingCause.BuildingGarage, c.Housing);
        }

        [Fact]
        public void LivabilityIsTheCauseOfAHighHome()
        {
            WealthCauses c = HomeWealth.Causes(new HomeWealthInput { Class = HomeClass.High, Livability = 60f, LandAffordable = 10f });
            Near(4.8f, c.LivabilityPoints);
            Near(0f, c.LandPoints);
            Assert.Equal(HousingCause.BuildingLivability, c.Housing);
        }
    }
}
