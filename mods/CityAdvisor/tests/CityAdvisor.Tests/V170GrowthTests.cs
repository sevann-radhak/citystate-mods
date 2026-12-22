using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 C7: the growth list of a business (design C2, C5, C6). Pure.</summary>
    public class V170GrowthTests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        /// <summary>A business that meets every line unless an option says otherwise.</summary>
        private static GrowthFacts Facts(bool maxHeight = false, int months = 5, int zoneMax = 12, int target = 6, bool landOk = true,
            bool demandOk = true, int fit = 100, LotMissing missing = LotMissing.None) => new GrowthFacts
        {
            Estate = "BR",
            Missing = missing,
            MonthsSinceWork = months,
            MaxHeight = maxHeight,
            ZoneMax = zoneMax,
            Target = target,
            LandNow = 60,
            LandNeeded = 40,
            LandOk = landOk,
            Demand = 50,
            DemandNeeded = 10,
            DemandOk = demandOk,
            FitPer100 = fit,
            FitSide = 0,
        };

        [Fact]
        public void TargetIsTheFirstFloorsThatReachOneAndAHalfTimesNow()
        {
            // Now 4 floors: 1.5 times is 6. The series goes 2, 4, 6 (each step adds 2).
            Assert.Equal(6, LotCheck.TargetFloors(4, 2, f => f + 2));
            // Now 1 floor: 1.5 times is 1.5, so the first value 2 is enough.
            Assert.Equal(2, LotCheck.TargetFloors(1, 1, f => f + 1));
            // Already at 1.5 times from the start: the start is the target.
            Assert.Equal(3, LotCheck.TargetFloors(2, 3, f => f + 1));
        }

        [Fact]
        public void TargetStopsWhenTheSeriesDoesNotGrow()
        {
            Assert.Equal(4, LotCheck.TargetFloors(10, 4, f => f));
        }

        [Fact]
        public void AllLinesMetGivesAReadyBusiness()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts());
            Assert.True(r.Growth);
            Assert.True(r.HasList);
            Assert.True(r.ReadyToBuild);
            Assert.Equal(new[] { LotCheckStep.Access, LotCheckStep.Utilities, LotCheckStep.Wait, LotCheckStep.ZoneFloors,
                LotCheckStep.LandMin, LotCheckStep.Demand, LotCheckStep.LandFit }, r.Rows.Select(x => x.Step).ToArray());
        }

        [Fact]
        public void TheZoneFloorsLineFailsWhenTheTargetIsAboveTheZone()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts(zoneMax: 4, target: 6));
            Assert.Equal(LotCheckStep.ZoneFloors, r.FirstFailingRow.Step);
            Assert.Equal(4, r.FirstFailingRow.Now);
            Assert.Equal(6, r.FirstFailingRow.Needed);
        }

        [Fact]
        public void WaitIsTheFirstLineWhenTheLastWorkIsRecent()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts(months: 1));
            Assert.Equal(LotCheckStep.Wait, r.FirstFailingRow.Step);
        }

        [Fact]
        public void RoadAndUtilitiesComeFirst()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts(missing: LotMissing.Road | LotMissing.Power));
            Assert.Equal(LotCheckStep.Access, r.FirstFailingRow.Step);
            Assert.False(r.Met(LotCheckStep.Utilities).Value);
        }

        [Fact]
        public void TheSectorsTallestBuildingHasNoList()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts(maxHeight: true));
            Assert.True(r.MaxHeight);
            Assert.False(r.HasList);
            Assert.Empty(r.Rows);
        }

        [Fact]
        public void TheMaxHeightTextSaysWhyThereIsNoList()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForGrowth(Facts(maxHeight: true)), English());
            Assert.NotNull(view);
            Assert.Empty(view.Lines);
            Assert.Null(view.Advice);
            Assert.Equal(English().Get(LotCheckKeys.MaxHeight), view.Note);
        }

        [Fact]
        public void TheZoneLineShowsTheFloorsAllowedAndNeeded()
        {
            LotCheckRow row = new LotCheckRow { Step = LotCheckStep.ZoneFloors, Met = false, Now = 4, Needed = 6 };
            Assert.Equal("Floors of the zone: 4 allowed, 6 needed", LotCheckText.LineText(row, false, English()));
            Assert.Equal(English().Get(LotCheckKeys.FixFloors), LotCheckText.ActionText(row, false, English()));
        }

        [Fact]
        public void TheCardTitleOfABusinessIsTheGrowthTitle()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForGrowth(Facts(months: 1)), English());
            Assert.Equal(English().Get(LotCheckKeys.TitleGrow), view.Title);
            Assert.Null(view.Note);   // The note about empty lots does not apply to a built business
        }

        [Fact]
        public void LinesAfterTheFirstNotMetKeepTheirMark()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForGrowth(Facts(zoneMax: 2, target: 3, demandOk: false)), English());
            LotListLine land = view.Lines[4], demand = view.Lines[5];
            Assert.True(land.Gray && land.Met && !land.Unknown);
            Assert.True(demand.Gray && !demand.Met && !demand.Unknown);
        }

        [Fact]
        public void ALineNotMetNeverShowsTheNumberItNeeds()
        {
            Assert.Equal(39, LotCheck.ShownNow(39.6, 40.0, met: false));
            Assert.Equal(0, LotCheck.ShownNow(1, 1, met: false));
            Assert.Equal(12.4, LotCheck.ShownNow(12.4, 40, met: false));
            Assert.Equal(40.2, LotCheck.ShownNow(40.2, 40, met: true));
        }

        [Fact]
        public void ALandTooDearAsksForFloorsOnlyWhenTheSectorAllowsThem()
        {
            GrowthFacts f = Facts(fit: 0);
            f.FitSide = 1;
            f.ZoneCanRise = true;
            Assert.Equal(English().Get(LotCheckKeys.FixFloors), LotCheckText.Build(LotCheck.ForGrowth(f), English()).Advice);
            f.ZoneCanRise = false;
            Assert.Null(LotCheckText.Build(LotCheck.ForGrowth(f), English()).Advice);
        }

        [Fact]
        public void TheRuleCheckSeesALandRuleThatChangedInTheGame()
        {
            Assert.False(LotCheckGuard.GrowthRuleAgrees(LotCheck.ForGrowth(Facts(landOk: false)), gameSaysGrows: true).Value);
            Assert.False(LotCheckGuard.GrowthRuleAgrees(LotCheck.ForGrowth(Facts()), gameSaysGrows: false).Value);
        }

        [Fact]
        public void TheRuleCheckAgreesWhenTheListAndTheGameSayTheSame()
        {
            LotCheckResult ok = LotCheck.ForGrowth(Facts());
            Assert.True(LotCheckGuard.GrowthRuleAgrees(ok, gameSaysGrows: true).Value);

            LotCheckResult zoneFails = LotCheck.ForGrowth(Facts(zoneMax: 4, target: 6));
            Assert.False(LotCheckGuard.GrowthRuleAgrees(zoneFails, gameSaysGrows: true).Value);
            Assert.True(LotCheckGuard.GrowthRuleAgrees(zoneFails, gameSaysGrows: false).Value);
        }

        [Fact]
        public void TheRuleCheckSkipsListsWithoutANumber()
        {
            Assert.Null(LotCheckGuard.GrowthRuleAgrees(null, true));
            Assert.Null(LotCheckGuard.GrowthRuleAgrees(LotCheck.ForGrowth(Facts(maxHeight: true)), true));
            Assert.Null(LotCheckGuard.GrowthRuleAgrees(LotCheck.ForUpgrade(new UpgradeFacts { HasHigherClass = false }), true));
        }

        [Fact]
        public void AQueueWithTheFourLinesMetIsAContradiction()
        {
            LotCheckResult ok = LotCheck.ForGrowth(Facts());
            Assert.False(LotCheckGuard.QueueAgrees(ok, inQueue: false).Value);
            Assert.True(LotCheckGuard.QueueAgrees(ok, inQueue: true).Value);
        }

        [Fact]
        public void AQueueWithALineNotMetIsNoInformationOutsideTheQueue()
        {
            LotCheckResult zoneFails = LotCheck.ForGrowth(Facts(zoneMax: 4, target: 6));
            Assert.Null(LotCheckGuard.QueueAgrees(zoneFails, inQueue: false));
            Assert.False(LotCheckGuard.QueueAgrees(zoneFails, inQueue: true).Value);
        }

        [Fact]
        public void AWorkInTheSameSectorNeedsTheZoneFloors()
        {
            LotCheckResult zoneFails = LotCheck.ForGrowth(Facts(zoneMax: 4, target: 6));
            Assert.False(LotCheckGuard.WorkAgrees(zoneFails, "BR", movedUp: false).Value);
            LotCheckResult ok = LotCheck.ForGrowth(Facts());
            Assert.True(LotCheckGuard.WorkAgrees(ok, "BR", movedUp: false).Value);
        }

        [Fact]
        public void TheDrawOfTheLandDoesNotCountForABusinessWork()
        {
            LotCheckResult r = LotCheck.ForGrowth(Facts(fit: 0));
            Assert.True(LotCheckGuard.WorkAgrees(r, "BR", movedUp: false).Value);
        }
    }
}
