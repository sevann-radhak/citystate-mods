using System.Collections.Generic;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Round 3 of the 1.1.0 polish: stop places, goal progress, trends, finance verdict and pulse bands.</summary>
    public class V110PolishTests
    {
        private static TransitLine Line(int id, params (float X, float Z)[] stops)
        {
            List<MapPoint> points = new();
            foreach ((float x, float z) in stops)
            {
                points.Add(new MapPoint(x, 0f, z));
            }
            return new TransitLine { Id = id, Number = id, Stops = points };
        }

        [Fact]
        public void TwoLinesAtTheSamePointAreOnePlace()
        {
            IReadOnlyList<StopPlace> places = StopPlaces.Of(new[] { Line(1, (100f, 100f)), Line(2, (101f, 100.5f)) });
            StopPlace place = Assert.Single(places);
            Assert.Equal(2, place.Lines.Count);
        }

        [Fact]
        public void StopsTenMetersApartAreTwoPlaces()
        {
            Assert.Equal(2, StopPlaces.Of(new[] { Line(1, (100f, 100f)), Line(2, (110f, 100f)) }).Count);
        }

        [Fact]
        public void NoLinesGiveNoPlaces()
        {
            Assert.Empty(StopPlaces.Of(new TransitLine[0]));
        }

        private static MilestoneGoalView Goal(float? value, float target, bool atMost, bool met = false, float? change3 = null)
        {
            return new MilestoneGoalView { Value = value, Target = target, AtMost = atMost, Met = met, Change3 = change3 };
        }

        [Fact]
        public void ProgressOfAnAtLeastGoalIsValueOverTarget()
        {
            Assert.Equal(0.328f, MilestoneRules.Progress(Goal(16.4f, 50f, false)), 3);
        }

        [Fact]
        public void ProgressOfAnAtMostGoalIsTargetOverValue()
        {
            Assert.Equal(0.667f, MilestoneRules.Progress(Goal(15f, 10f, true)), 3);
        }

        [Fact]
        public void ProgressIsOneWhenMetAndZeroWithoutValue()
        {
            Assert.Equal(1f, MilestoneRules.Progress(Goal(60f, 50f, false, met: true)));
            Assert.Equal(0f, MilestoneRules.Progress(Goal(null, 50f, false)));
        }

        [Fact]
        public void TowardFollowsTheDirectionOfTheGoal()
        {
            Assert.True(MilestoneRules.Toward(Goal(15f, 10f, true, change3: -0.5f)));
            Assert.False(MilestoneRules.Toward(Goal(15f, 50f, false, change3: -0.2f)));
            Assert.Null(MilestoneRules.Toward(Goal(15f, 50f, false, change3: null)));
            Assert.Null(MilestoneRules.Toward(Goal(15f, 50f, false, change3: 0.01f)));
        }

        [Fact]
        public void TrendHasADeadBand()
        {
            Assert.Equal(TrendDirection.Flat, Trend.Of(0.4, 0.5));
            Assert.Equal(TrendDirection.Up, Trend.Of(5, 0.5));
            Assert.Equal(TrendDirection.Down, Trend.Of(-2.9, 0.5));
            Assert.Equal(TrendDirection.Unknown, Trend.Of(null, 0.5));
            Assert.Equal(Mood.Bad, Trend.MoodOf(TrendDirection.Down, true));
            Assert.Equal(Mood.Good, Trend.MoodOf(TrendDirection.Down, false));
            Assert.Equal(Mood.Neutral, Trend.MoodOf(TrendDirection.Flat, true));
        }

        private static FinanceSnapshot Finance(double balance, double flow, double room = 0, double tax = 0, double costs = 0, double debt = 0, double limit = 0)
        {
            return new FinanceSnapshot
            {
                Balance = balance,
                MonthlyCashFlow = flow,
                AutoLoan = room > 0,
                AutoLoanRoom = room,
                TaxRevenue = tax,
                ServiceCosts = costs,
                DebtTotal = debt,
                DebtLimit = limit,
                ModeledGdp = limit,   // 1.3.0: a debt is judged only with the GDP of the same moment
            };
        }

        [Fact]
        public void TheVerdictReadsTheFlowAndTheMonthsOfCash()
        {
            Assert.Equal(FinanceVerdict.Deficit, FinanceView.Verdict(Finance(116109, -24022, 1560000)));
            Assert.Equal(FinanceVerdict.Urgent, FinanceView.Verdict(Finance(30, -10)));
            Assert.Equal(FinanceVerdict.Surplus, FinanceView.Verdict(Finance(100, 1)));
        }

        [Fact]
        public void TaxCoverAndDebtLevel()
        {
            Assert.Equal(95, FinanceView.TaxCover(Finance(0, 0, tax: 269821, costs: 284690)));
            Assert.Null(FinanceView.TaxCover(Finance(0, 0, tax: 10, costs: 0)));
            Assert.Equal(Mood.Good, FinanceView.DebtLevel(Finance(0, 0, debt: 559142, limit: 2197055)));
            Assert.Equal(Mood.Bad, FinanceView.DebtLevel(Finance(0, 0, debt: 60, limit: 100)));
            Assert.Equal(Mood.Neutral, FinanceView.DebtLevel(Finance(0, 0, debt: 60, limit: 0)));
        }

        [Theory]
        [InlineData(70f, Mood.Good)]
        [InlineData(69.9f, Mood.Fair)]
        [InlineData(40f, Mood.Fair)]
        [InlineData(39f, Mood.Bad)]
        public void ThePulseBands(float value, Mood expected)
        {
            Assert.Equal(expected, PulseCatalog.BandOf(value));
        }
    }
}
