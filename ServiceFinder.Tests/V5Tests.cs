using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using ServiceFinder.src.Core.Rules;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ServiceFinder.Tests
{
    /// <summary>Trend and forecast of one building, from its monthly samples.</summary>
    public class UsageTrendTests
    {
        private static UsageSample S(float users, float capacity = 100f) => new(users, capacity);

        [Fact]
        public void OneSampleIsUnknown()
        {
            UsageTrend trend = UsageTrend.From(new[] { S(50f) });
            Assert.False(trend.Known);
            Assert.Null(trend.MonthsToFull);
        }

        [Fact]
        public void RisingTrendGivesPaceAndMonthsToFull()
        {
            // +10 users a month on 100 places: 70 now, so 3 months to full.
            UsageTrend trend = UsageTrend.From(new[] { S(50f), S(60f), S(70f) });
            Assert.True(trend.IsRising);
            Assert.Equal(0.1f, trend.ChangePerMonth, 3);
            Assert.Equal(3, trend.MonthsToFull);
        }

        [Fact]
        public void AlreadyFullMeansZeroMonths()
        {
            UsageTrend trend = UsageTrend.From(new[] { S(95f), S(105f) });
            Assert.Equal(0, trend.MonthsToFull);
        }

        [Fact]
        public void FallingTrendHasNoForecast()
        {
            UsageTrend trend = UsageTrend.From(new[] { S(70f), S(60f) });
            Assert.True(trend.IsFalling);
            Assert.Null(trend.MonthsToFull);
        }

        [Fact]
        public void SmallChangeIsStable()
        {
            UsageTrend trend = UsageTrend.From(new[] { S(50f), S(50.2f) });
            Assert.True(trend.IsStable);
        }

        [Fact]
        public void ForecastIsCappedAtTwentyFourMonths()
        {
            UsageTrend trend = UsageTrend.From(new[] { S(10f, 1000f), S(11f, 1000f) });
            Assert.Equal(UsageTrend.MaxMonths, trend.MonthsToFull);
        }
    }

    /// <summary>Monthly history: what is kept, what is recorded and how it fills the trend.</summary>
    public class UsageHistoryTests
    {
        private static BuildingSnapshot Eligible(int lot, float users) => new()
        {
            LotIndex = lot,
            Category = Category.Education,
            IsBuilt = true,
            IsOpen = true,
            Users = users,
            Capacity = 100f,
        };

        [Fact]
        public void KeepsOnlyTheLastSixSamples()
        {
            var history = new UsageHistory();
            for (int month = 1; month <= 8; month++)
            {
                history.RecordMonth(new[] { Eligible(1, month * 10f) });
            }

            IReadOnlyList<UsageSample> samples = history.SamplesOf(1);
            Assert.Equal(UsageHistory.MaxSamples, samples.Count);
            Assert.Equal(80f, samples[samples.Count - 1].Users);
            Assert.Equal(30f, samples[0].Users);
        }

        [Fact]
        public void TrendNeedsTwoMonths()
        {
            var history = new UsageHistory();
            var one = new[] { Eligible(1, 50f) };
            history.RecordMonth(one);
            history.Fill(one);
            Assert.False(one[0].Trend.Known);

            history.RecordMonth(new[] { Eligible(1, 60f) });
            history.Fill(one);
            Assert.True(one[0].Trend.Known);
        }

        [Fact]
        public void ReusedLotWithAnotherCategoryStartsOver()
        {
            var history = new UsageHistory();
            history.RecordMonth(new[] { Eligible(9, 40f) });
            history.RecordMonth(new[] { Eligible(9, 50f) });
            Assert.Equal(2, history.SamplesOf(9).Count);

            var park = new BuildingSnapshot { LotIndex = 9, Category = Category.Parks, IsBuilt = true, IsOpen = true, Users = 10f, Capacity = 100f };
            history.RecordMonth(new[] { park });
            Assert.Equal(Category.Parks, history.CategoryOf(9));
            Assert.Single(history.SamplesOf(9));

            var fill = new[] { Eligible(9, 60f) };
            history.Fill(fill);
            Assert.False(fill[0].Trend.Known);
        }

        [Fact]
        public void LotThatIsNoLongerEligibleLosesItsHistory()
        {
            var history = new UsageHistory();
            history.RecordMonth(new[] { Eligible(3, 40f), Eligible(4, 40f) });
            history.RecordMonth(new[] { Eligible(4, 50f) });
            Assert.Empty(history.SamplesOf(3));
            Assert.Equal(2, history.SamplesOf(4).Count);
            Assert.Equal(1, history.Count);
        }

        [Fact]
        public void ClosedAndUtilityBuildingsAreNotRecorded()
        {
            var history = new UsageHistory();
            var closed = new BuildingSnapshot { LotIndex = 2, Category = Category.Education, IsBuilt = true, IsOpen = false, Users = 5f, Capacity = 100f };
            var power = new BuildingSnapshot { LotIndex = 3, Category = Category.Energy, IsBuilt = true, IsOpen = true, Users = 5f, Capacity = 100f };
            history.RecordMonth(new[] { closed, power });
            Assert.Equal(0, history.Count);
        }

        [Fact]
        public void RestoreIgnoresDamagedLists()
        {
            var history = new UsageHistory();
            history.Restore(4, Category.Education, Enumerable.Range(0, 7).Select(i => new UsageSample(i, 100f)));
            history.Restore(5, Category.Education, new List<UsageSample>());
            Assert.Equal(0, history.Count);

            history.Restore(6, Category.Education, new[] { new UsageSample(10f, 100f), new UsageSample(20f, 100f) });
            Assert.Equal(1, history.Count);
        }
    }

    /// <summary>The "filling soon" warning: not full yet, and full within three months.</summary>
    public class FillingSoonRuleTests
    {
        private static BuildingSnapshot Open(float users, UsageTrend trend, bool isOpen = true) => new()
        {
            Category = Category.Education,
            IsBuilt = true,
            IsOpen = isOpen,
            Users = users,
            Capacity = 100f,
            Trend = trend,
        };

        [Fact]
        public void WarnsWhenFullWithinThreeMonths()
        {
            Diagnosis d = new FillingSoonRule().Evaluate(Open(80f, new UsageTrend(true, 0.1f, 2)), new CityState());
            Assert.NotNull(d);
            Assert.Equal(Severity.Warning, d.Severity);
            Assert.Equal(ProblemId.FillingSoon, d.Problem);
            Assert.Equal(2, d.Args[0]);
        }

        [Fact]
        public void NoWarningWhenFarFromFull()
        {
            Assert.Null(new FillingSoonRule().Evaluate(Open(80f, new UsageTrend(true, 0.02f, 5)), new CityState()));
        }

        [Fact]
        public void NearlyFullIsLeftToTheOtherRule()
        {
            Assert.Null(new FillingSoonRule().Evaluate(Open(96f, new UsageTrend(true, 0.01f, 1)), new CityState()));
        }

        [Fact]
        public void ClosedBuildingIsNotWarned()
        {
            Assert.Null(new FillingSoonRule().Evaluate(Open(80f, new UsageTrend(true, 0.1f, 2), isOpen: false), new CityState()));
        }
    }

    /// <summary>Median cost, cost per user and the expensive-for-its-use hint.</summary>
    public class CostInsightTests
    {
        private static BuildingReport Report(float cost, float usage, Category category = Category.Education, bool open = true, float users = 100f)
        {
            var snapshot = new BuildingSnapshot
            {
                Category = category,
                IsBuilt = true,
                IsOpen = open,
                Users = users,
                Capacity = 100f,
                MonthlyCost = cost,
            };
            return new BuildingReport(snapshot, 1, Diagnosis.Ok, usage);
        }

        [Fact]
        public void MedianOfOddAndEvenCounts()
        {
            Assert.Equal(200f, CostInsight.MedianCost(new[] { Report(100f, 0.5f), Report(300f, 0.5f), Report(200f, 0.5f) }, Category.Education));
            Assert.Equal(200f, CostInsight.MedianCost(new[] { Report(100f, 0.5f), Report(300f, 0.5f) }, Category.Education));
        }

        [Fact]
        public void ClosedBuildingsAreLeftOutOfTheMedian()
        {
            var reports = new[] { Report(100f, 0f, open: false), Report(300f, 0.5f) };
            Assert.Equal(300f, CostInsight.MedianCost(reports, Category.Education));
        }

        [Fact]
        public void CostPerUserUsesTheUsers()
        {
            BuildingSnapshot s = Report(300f, 1f, users: 100f).Snapshot;
            Assert.Equal(3f, CostInsight.PerUser(s), 3);
        }

        [Fact]
        public void LittleUsedAndAboveMedianIsExpensive()
        {
            Assert.True(CostInsight.IsExpensiveForUse(Report(500f, 0.2f), 200f));
        }

        [Fact]
        public void BusyBuildingIsNotExpensiveForUse()
        {
            Assert.False(CostInsight.IsExpensiveForUse(Report(500f, 0.5f), 200f));
        }

        [Fact]
        public void UtilitiesAreNeverExpensiveForUse()
        {
            Assert.False(CostInsight.IsExpensiveForUse(Report(500f, 0.1f, Category.Energy), 200f));
        }
    }

    /// <summary>Sort and filter of the Buildings tab.</summary>
    public class BuildingOrderTests
    {
        private static BuildingReport R(string name, float usage, float cost = 0f, Severity severity = Severity.Ok, bool open = true,
            UsageTrend? trend = null)
        {
            var snapshot = new BuildingSnapshot
            {
                TypeName = name,
                Category = Category.Education,
                IsBuilt = true,
                IsOpen = open,
                MonthlyCost = cost,
                Trend = trend ?? UsageTrend.Unknown,
            };
            Diagnosis diagnosis = severity == Severity.Ok ? Diagnosis.Ok : new Diagnosis(severity, ProblemId.NearlyFull);
            return new BuildingReport(snapshot, 1, diagnosis, usage);
        }

        private static List<string> Names(IEnumerable<BuildingReport> reports) => reports.Select(r => r.Snapshot.TypeName).ToList();

        [Fact]
        public void UsageSortIsFullestFirst()
        {
            var reports = new[] { R("A", 0.2f), R("B", 0.9f), R("C", 0.5f) };
            Assert.Equal(new[] { "B", "C", "A" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Usage, BuildingFilter.All)));
        }

        [Fact]
        public void CostSortIsMostExpensiveFirst()
        {
            var reports = new[] { R("A", 0.5f, 10f), R("B", 0.5f, 300f), R("C", 0.5f, 50f) };
            Assert.Equal(new[] { "B", "C", "A" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Cost, BuildingFilter.All)));
        }

        [Fact]
        public void NameSortIsByTypeThenNumber()
        {
            var reports = new[] { R("School", 0.5f), R("Clinic", 0.5f) };
            Assert.Equal(new[] { "Clinic", "School" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Name, BuildingFilter.All)));
        }

        [Fact]
        public void TrendSortPutsUnknownLast()
        {
            var reports = new[]
            {
                R("unknown", 0.5f),
                R("slow", 0.5f, trend: new UsageTrend(true, 0.01f, null)),
                R("fast", 0.5f, trend: new UsageTrend(true, 0.10f, 3)),
            };
            Assert.Equal(new[] { "fast", "slow", "unknown" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Trend, BuildingFilter.All)));
        }

        [Fact]
        public void FiltersKeepTheRightBuildings()
        {
            var reports = new[]
            {
                R("ok", 0.5f),
                R("problem", 0.5f, severity: Severity.Warning),
                R("full", 0.97f),
                R("closed", 0f, open: false),
            };
            Assert.Equal(new[] { "problem" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Name, BuildingFilter.Problems)));
            Assert.Equal(new[] { "full" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Name, BuildingFilter.Full)));
            Assert.Equal(new[] { "closed" }, Names(BuildingOrder.Apply(reports, null, BuildingSort.Name, BuildingFilter.Closed)));
            Assert.Equal(4, BuildingOrder.Apply(reports, null, BuildingSort.Name, BuildingFilter.All).Count());
        }
    }

    /// <summary>Suggested place for a new building of one service.</summary>
    public class SuggestedSiteTests
    {
        private static ServiceNeed Uncovered(float users) => new(CoverageService.Elementary, users, -1, -1f);
        private static ServiceNeed Far(float users, float distance = 500f) => new(CoverageService.Elementary, users, 7, distance);

        private static LotNeedSnapshot Lot(float x, params ServiceNeed[] needs) =>
            new(0, true, x, 0f, 0f, needs);

        [Fact]
        public void CentreIsWeightedByDemand()
        {
            var lots = new[] { Lot(0f, Uncovered(10f)), Lot(100f, Uncovered(30f)) };
            Assert.True(SuggestedSite.TryFind(lots, CoverageService.Elementary, new (float, float, float)[0], out SuggestedSite site));
            Assert.Equal(75f, site.X, 3);
        }

        [Fact]
        public void FarOnlyFallbackWhenCentreIsNearAnExistingSchool()
        {
            // Centre is (0*30 + 400*10) / 40 = 100, right at the existing school. The far lot alone is 300 m away.
            var lots = new[] { Lot(0f, Uncovered(30f)), Lot(400f, Far(10f)) };
            var existing = new[] { (100f, 0f, 0f) };
            Assert.True(SuggestedSite.TryFind(lots, CoverageService.Elementary, existing, out SuggestedSite site));
            Assert.Equal(400f, site.X, 3);
        }

        [Fact]
        public void NoSuggestionWhenTheFarLotsAreNearToo()
        {
            var lots = new[] { Lot(0f, Uncovered(30f)), Lot(250f, Far(10f)) };
            var existing = new[] { (100f, 0f, 0f) };
            Assert.False(SuggestedSite.TryFind(lots, CoverageService.Elementary, existing, out _));
        }

        [Fact]
        public void LotsCoveredNearbyAreIgnored()
        {
            var covered = new ServiceNeed(CoverageService.Elementary, 30f, 7, 50f);
            Assert.False(SuggestedSite.TryFind(new[] { Lot(0f, covered) }, CoverageService.Elementary, new (float, float, float)[0], out _));
        }

        [Fact]
        public void OtherServicesAreIgnored()
        {
            var hospitalNeed = new ServiceNeed(CoverageService.Hospital, 30f, -1, -1f);
            Assert.False(SuggestedSite.TryFind(new[] { Lot(0f, hospitalNeed) }, CoverageService.Elementary, new (float, float, float)[0], out _));
        }
    }

    /// <summary>Trend arrows and insight texts, with keys only.</summary>
    public class InsightTextsTests
    {
        private static InsightTexts Texts()
        {
            var values = new Dictionary<string, string>
            {
                [TextKeys.TrendRising] = "{0} %/month · full in ~{1} months",
                [TextKeys.TrendStable] = "Stable",
                [TextKeys.TrendUnknown] = "Needs 2 months",
                [TextKeys.TrendFalling] = "{0} %/month",
            };
            return new InsightTexts(new TextFormatter(new TestData.DictionarySource(values)));
        }

        [Fact]
        public void ArrowsShowTheDirection()
        {
            InsightTexts texts = Texts();
            Assert.Equal("↑", texts.Arrow(new UsageTrend(true, 0.1f, 3)));
            Assert.Equal("↓", texts.Arrow(new UsageTrend(true, -0.1f, null)));
            Assert.Equal("→", texts.Arrow(new UsageTrend(true, 0f, null)));
            Assert.Equal(string.Empty, texts.Arrow(UsageTrend.Unknown));
        }

        [Fact]
        public void AsciiFallbackWhenTheFontLacksArrows()
        {
            InsightTexts texts = Texts();
            texts.Arrows = InsightTexts.ArrowSet.Ascii;
            Assert.Equal("+", texts.Arrow(new UsageTrend(true, 0.1f, 3)));
            Assert.Equal("-", texts.Arrow(new UsageTrend(true, -0.1f, null)));
            Assert.Equal("=", texts.Arrow(new UsageTrend(true, 0f, null)));
        }

        [Fact]
        public void RisingLineHasSignedPercentAndMonths()
        {
            Assert.Equal("+10 %/month · full in ~3 months", Texts().Trend(new UsageTrend(true, 0.10f, 3)));
        }

        [Fact]
        public void UnknownAndStableLines()
        {
            Assert.Equal("Needs 2 months", Texts().Trend(UsageTrend.Unknown));
            Assert.Equal("Stable", Texts().Trend(new UsageTrend(true, 0.001f, null)));
        }
    }
}
