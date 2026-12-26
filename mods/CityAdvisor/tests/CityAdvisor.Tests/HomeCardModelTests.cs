using System.Linq;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P1: the texts of the home card (view spec V3.1), with the real English file.</summary>
    public class HomeCardModelTests
    {
        private static readonly TextFormatter Text = new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        private static HomeWealthInput Home(HomeClass c, float p, float t, float pr, float hv, int s, float cs, float h)
        {
            var home = new HomeWealthInput
            {
                Class = c, Productivity = p, TaxScore = t, PropertyRent = pr, HomeValue = hv, Health = s, CommuteSeconds = cs, HealthcareCost = h,
            };
            return home with { GameWealth = HomeWealth.Wealth(home) };
        }

        // The cases 1, 2, 4, 6 and 7 of HomeWealthTests.
        private static readonly HomeWealthInput Case1 = Home(HomeClass.Low, 60f, 60f, 70f, 30f, 80, 300f, 3.72f);
        private static readonly HomeWealthInput Case2 = Home(HomeClass.Low, 60f, 60f, 13.6f, 65f, 80, 300f, 4f);
        private static readonly HomeWealthInput Case4 = Home(HomeClass.Middle, 80f, 60f, 67f, 40f, 90, 300f, 1.577f);
        private static readonly HomeWealthInput Case6 = Home(HomeClass.Low, 50f, 60f, 60f, 40f, 50, 1200f, 10f);
        private static readonly HomeWealthInput Case7 = Home(HomeClass.Low, 10f, 60f, 20f, 40f, 0, 2400f, 20f);

        private static HomeCardModel Build(HomeWealthInput h, HomeRiskLine risk = null, bool on = true) =>
            HomeCardBuilder.Build(h, risk, on, Text, Text.Culture);

        [Fact]
        public void ALowHomeWithEnoughWealthIsReady()
        {
            HomeCardModel m = Build(Case1);
            Assert.Equal(CardChip.Ready, m.Chip);
            Assert.Equal(Text.Get(WealthKeys.HomeStatusReadyMiddle), m.Status);
            Assert.Equal("41.6 / 100", m.Wealth);
            Assert.Equal(41, m.UpMark);
            Assert.Null(m.SumNote);
        }

        [Fact]
        public void ALowHomeSaysThePointsThatAreMissing()
        {
            HomeCardModel m = Build(Case2);
            Assert.Equal(CardChip.None, m.Chip);
            Assert.Contains("13.0", m.Status);
            Assert.Equal(HomeWealth.MainBrake(Case2), m.Rows.Single(r => r.IsBrake).Row);
        }

        [Fact]
        public void PointsThatAreMissingAreNeverZero()
        {
            Assert.Contains("0.1 points", Build(Case2 with { GameWealth = 40.98f }).Status);
            Assert.Contains("0.1 points", Build(Case4 with { GameWealth = 39.98f }).Status);
        }

        [Fact]
        public void AMiddleHomeShowsTheWayUpOrTheFloor()
        {
            HomeCardModel up = Build(Case4);
            Assert.Equal(CardChip.None, up.Chip);
            Assert.Equal(Text.Get(WealthKeys.HomeStatusToHigh, "19.4"), up.Status);

            HomeCardModel below = Build(Case4 with { GameWealth = 38f });
            Assert.Equal(CardChip.Low, below.Chip);
            Assert.Contains("2.0", below.Status);
        }

        [Fact]
        public void AHighHomeShowsThePointsAboveItsFloor()
        {
            HomeCardModel m = Build(Case4 with { Class = HomeClass.High, GameWealth = 80f });
            Assert.Equal(CardChip.Ok, m.Chip);
            Assert.Contains("10.0", m.Status);
            Assert.Null(m.UpMark);
        }

        [Fact]
        public void ASumBelowZeroHasANote()
        {
            HomeCardModel m = Build(Case7);
            Assert.Contains("\u221225.0", m.SumNote);
            Assert.Equal("0.0 / 100", m.Wealth);
        }

        [Fact]
        public void EachRowHasItsShareOfItsBest()
        {
            HomeCardModel m = Build(Case6);
            var parts = HomeWealth.Parts(Case6);
            foreach (HomeCardRow r in m.Rows)
            {
                WealthPart p = parts.Single(x => x.Row == r.Row);
                float? want = p.Best > 0f ? System.Math.Max(0f, System.Math.Min(1f, p.Points / p.Best)) : (float?)null;
                Assert.Equal(want, r.Share);
            }
        }

        [Fact]
        public void TheFiveRowsHaveTheirPointsAndTheBrake()
        {
            HomeCardModel m = Build(Case6);
            Assert.Equal(new[] { WealthRow.Jobs, WealthRow.Health, WealthRow.Housing, WealthRow.Taxes, WealthRow.Commute }, m.Rows.Select(r => r.Row));
            Assert.Equal(WealthRow.Jobs, m.Rows.Single(r => r.IsBrake).Row);
            Assert.Equal("Main blocker \u00B7 Jobs", m.BrakeTitle);
            Assert.Equal("\u22127.0", m.Rows[1].Points);
            Assert.Equal("+17.0", m.Rows[2].Points);
            Assert.Equal("0.0", m.Rows[3].Points);
            Assert.Equal("can win 14.0", m.Rows[3].CanWin);
            Assert.NotNull(m.Fix);
        }

        [Fact]
        public void WithoutAMarginThereIsNoBrake()
        {
            HomeCardModel m = Build(Home(HomeClass.Low, 100f, 100f, 80.6f, 50f, 100, 300f, 0f));
            Assert.Null(m.BrakeTitle);
            Assert.Null(m.Fix);
            Assert.Equal(Text.Get(WealthKeys.HomeCauseNone), m.Cause);
            Assert.All(m.Rows, r => Assert.Equal("\u2014", r.CanWin));
        }

        [Fact]
        public void AChangedFormulaHidesTheBreakdown()
        {
            HomeCardModel m = Build(Case1, on: false);
            Assert.True(m.Hidden);
            Assert.Empty(m.Rows);
            Assert.Equal(Text.Get(WealthKeys.HomeFormulaChanged), m.HiddenText);
        }

        [Fact]
        public void TheRiskOfNowHasItsText()
        {
            HomeCardModel down = Build(Case4, new HomeRiskLine(Case4, RiskCause.WillMoveDown, 0, Severity.Watch));
            Assert.Equal(Severity.Watch, down.RiskLevel);
            Assert.Contains("low income", down.RiskText);
            Assert.Contains("flood", Build(Case4, new HomeRiskLine(Case4, RiskCause.Flood, 2, Severity.Critical)).RiskText);
            Assert.Null(Build(Case4).RiskText);
        }

        [Fact]
        public void TheKeyFollowsWhatTheCardShows()
        {
            Assert.Equal(Build(Case1).Key, Build(Case1 with { }).Key);
            Assert.NotEqual(Build(Case1).Key, Build(Case1 with { GameWealth = Case1.GameWealth + 0.1f }).Key);
        }

        [Fact]
        public void EveryBrakeHasItsCauseInFull()
        {
            // No argument is left out: a text with a missing argument keeps its placeholder.
            foreach (HomeWealthInput h in new[]
            {
                Case1, Case2, Case4, Case6, Case7,
                Case6 with { Workers = 10, Employed = 2 }, Case6 with { Workers = 10, Employed = 10 },
                Home(HomeClass.Low, 95f, 60f, 80f, 50f, 100, 1800f, 0f), Home(HomeClass.Middle, 95f, 40f, 88f, 50f, 100, 300f, 0f),
                Home(HomeClass.Middle, 95f, 70f, 88f, 50f, 100, 300f, 0f), Home(HomeClass.Low, 98f, 99f, 80f, 50f, 0, 300f, 20f),
            })
            {
                HomeCardModel m = Build(h);
                Assert.DoesNotContain("{", m.Cause + m.Fix + m.Status);
            }
        }
    }
}
