using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.2.1 audit items: building budget (G-03), risk of closing (G-04), abandoned causes (G-05), history file (R-07), settings save (R-08).</summary>
    public class V121AuditTests
    {
        private static readonly DiagnosisEngine Engine = DiagnosisEngine.Default;

        private static BuildingSnapshot Building(Action<BuildingSnapshotBuilder> change = null)
        {
            var b = new BuildingSnapshotBuilder();
            change?.Invoke(b);
            return b.Build();
        }

        /// <summary>Init-only properties: collect the choices, then build once.</summary>
        private sealed class BuildingSnapshotBuilder
        {
            public Category Category = Category.Education;
            public bool IsBuilt = true;
            public bool IsOpen = true;
            public bool IsConstructing;
            public bool IsUpgrading;
            public bool IsVacant;
            public LotStatus? Status;
            public float BuildingBudget = 100f;
            public float Users = 50f;
            public float Capacity = 100f;
            public float Workers = 10f;
            public float Jobs = 10f;
            public int FloodChecks;
            public int RoadlessPasses;
            public bool LostRoadAccess;
            public bool IsFleet;
            public float X;
            public float Z;

            public BuildingSnapshot Build() => new BuildingSnapshot
            {
                Category = Category, TypeName = "School", IsBuilt = IsBuilt, IsOpen = IsOpen, IsConstructing = IsConstructing,
                IsUpgrading = IsUpgrading, IsVacant = IsVacant, Status = Status, BuildingBudget = BuildingBudget, Users = Users,
                Capacity = Capacity, Workers = Workers, Jobs = Jobs, FundingPercent = 100f, Floors = 1, MaxFloors = 3,
                FloodChecks = FloodChecks, RoadlessPasses = RoadlessPasses, LostRoadAccess = LostRoadAccess, IsFleet = IsFleet, X = X, Z = Z,
            };
        }

        // ---------- G-03: the budget of the building ----------

        [Theory]
        [InlineData(100f, ProblemId.None, Severity.Ok)]
        [InlineData(90f, ProblemId.LowBuildingBudget, Severity.Watch)]
        [InlineData(75f, ProblemId.LowBuildingBudget, Severity.Watch)]
        [InlineData(74f, ProblemId.LowBuildingBudget, Severity.Warning)]
        [InlineData(0f, ProblemId.LowBuildingBudget, Severity.Warning)]
        public void LowBuildingBudgetHasItsLevels(float budget, ProblemId problem, Severity severity)
        {
            Diagnosis d = Engine.Diagnose(Building(b => { b.BuildingBudget = budget; b.Users = b.Capacity * 0.6f; }), TestData.Calm());   // 1.3.0: a half-empty building at 75 % or more is not a problem
            Assert.Equal(problem, d.Problem);
            Assert.Equal(severity, d.Severity);
        }

        [Fact]
        public void TheBudgetRuleComesAfterStaffingAndCapacity()
        {
            Assert.Equal(ProblemId.NoWorkers, Engine.Diagnose(Building(b => { b.BuildingBudget = 50f; b.Workers = 0f; }), TestData.Calm()).Problem);
            Assert.Equal(ProblemId.Full, Engine.Diagnose(Building(b => { b.BuildingBudget = 50f; b.Users = 100f; }), TestData.Calm()).Problem);
            Assert.Equal(ProblemId.NearlyFull, Engine.Diagnose(Building(b => { b.BuildingBudget = 50f; b.Users = 96f; }), TestData.Calm()).Problem);
        }

        [Fact]
        public void UtilitiesAndDepotsDoNotUseTheBuildingBudget()
        {
            Assert.Equal(ProblemId.None, Engine.Diagnose(Building(b => { b.Category = Category.Energy; b.BuildingBudget = 10f; }), TestData.Calm()).Problem);
            Assert.NotEqual(ProblemId.LowBuildingBudget, Engine.Diagnose(Building(b => { b.IsFleet = true; b.BuildingBudget = 10f; }), TestData.Calm()).Problem);
        }

        [Fact]
        public void TheBudgetTextsGiveBothNumbersAndAnAction()
        {
            Diagnosis d = Engine.Diagnose(Building(b => b.BuildingBudget = 60f), TestData.Calm());
            Assert.Equal(new object[] { 60, 100 }, d.Args.ToArray());
            Assert.Equal("cityadvisor.cause.lowBuildingBudget", ProblemKeys.Cause(d.Problem));
            Assert.Equal("cityadvisor.fix.lowBuildingBudget", ProblemKeys.Fix(d.Problem));
        }

        // ---------- G-04: risk of closing ----------

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        public void FloodChecksFromTheFirstOneAreARisk(int checks)
        {
            Diagnosis d = Engine.Diagnose(Building(b => b.FloodChecks = checks), TestData.Calm());
            Assert.Equal(ProblemId.FloodRisk, d.Problem);
            Assert.Equal(Severity.Warning, d.Severity);
            Assert.Equal(new object[] { checks, Thresholds.BlockedChecks }, d.Args.ToArray());
        }

        [Theory]
        [InlineData(0, true)]
        [InlineData(1, false)]
        [InlineData(4, false)]
        public void RoadChecksFromTheFirstOneAreARisk(int passes, bool lost)
        {
            Diagnosis d = Engine.Diagnose(Building(b => { b.RoadlessPasses = passes; b.LostRoadAccess = lost; }), TestData.Calm());
            Assert.Equal(ProblemId.NoRoadRisk, d.Problem);
            Assert.Equal(Severity.Warning, d.Severity);
            Assert.Equal(passes, d.Args[0]);
        }

        [Fact]
        public void AtFiveChecksItIsTheOldCriticalState()
        {
            Assert.Equal(ProblemId.Flooded, Engine.Diagnose(Building(b => { b.IsOpen = false; b.FloodChecks = 5; }), TestData.Calm()).Problem);
            Assert.Equal(ProblemId.NoRoad, Engine.Diagnose(Building(b => { b.IsOpen = false; b.RoadlessPasses = 5; b.LostRoadAccess = true; }), TestData.Calm()).Problem);
        }

        [Fact]
        public void TheRiskHasOneTitleAndItsOwnCauseAndFix()
        {
            Assert.Equal(ProblemKeys.Status(ProblemId.FloodRisk), ProblemKeys.Status(ProblemId.NoRoadRisk));
            Assert.Equal(ProblemKeys.Title(ProblemId.FloodRisk), ProblemKeys.Title(ProblemId.NoRoadRisk));
            Assert.NotEqual(ProblemKeys.Cause(ProblemId.FloodRisk), ProblemKeys.Cause(ProblemId.NoRoadRisk));
            Assert.NotEqual(ProblemKeys.Fix(ProblemId.FloodRisk), ProblemKeys.Fix(ProblemId.NoRoadRisk));
        }

        // ---------- G-05: the cause of an abandoned building ----------

        [Theory]
        [InlineData(LotStatus.AbandonedPower, ProblemId.AbandonedPower)]
        [InlineData(LotStatus.AbandonedWater, ProblemId.AbandonedWater)]
        [InlineData(LotStatus.AbandonedRoadAccess, ProblemId.AbandonedRoad)]
        [InlineData(LotStatus.AbandonedTransport, ProblemId.AbandonedTransport)]
        [InlineData(LotStatus.AbandonedLowDemand, ProblemId.AbandonedLowDemand)]
        [InlineData(LotStatus.AbandonedLowLandValue, ProblemId.AbandonedLowLandValue)]
        [InlineData(LotStatus.AbandonedFlood, ProblemId.AbandonedFlood)]
        public void EachAbandonedStateHasItsOwnCause(LotStatus status, ProblemId expected)
        {
            Diagnosis d = Engine.Diagnose(Building(b => { b.IsBuilt = false; b.IsOpen = false; b.Status = status; }), TestData.Calm());
            Assert.Equal(expected, d.Problem);
            Assert.Equal(Severity.Critical, d.Severity);
            Assert.Equal(ProblemKeys.Status(ProblemId.Abandoned), ProblemKeys.Status(d.Problem));   // The same short word: "Abandoned"
            Assert.NotEqual(ProblemKeys.Fix(ProblemId.Abandoned), ProblemKeys.Fix(d.Problem));
        }

        [Theory]
        [InlineData(LotStatus.Constructing)]
        [InlineData(LotStatus.Upgrading)]
        [InlineData(LotStatus.Provisional)]
        public void ABuildingBeingBuiltIsNeverAbandoned(LotStatus status)
        {
            Diagnosis d = Engine.Diagnose(Building(b => { b.IsBuilt = false; b.IsOpen = false; b.Status = status; }), TestData.Calm());
            Assert.NotEqual(Severity.Critical, d.Severity);
            Assert.True(d.Problem is ProblemId.UnderConstruction or ProblemId.Upgrading);
        }

        [Fact]
        public void ALotWithNoStateKeepsTheGeneralAbandonedText()
        {
            Diagnosis d = Engine.Diagnose(Building(b => { b.IsBuilt = false; b.IsOpen = false; }), TestData.Calm());
            Assert.Equal(ProblemId.Abandoned, d.Problem);
        }

        [Fact]
        public void TheLotStatusHasTheGamesNamesAndValues()
        {
            string[] names = { "Provisional", "Vacant", "Constructing", "Upgrading", "Built", "AbandonedPower", "AbandonedWater",
                "AbandonedRoadAccess", "AbandonedTransport", "AbandonedLowDemand", "AbandonedLowLandValue", "AbandonedFlood" };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.Equal(names[i], ((LotStatus)i).ToString());
            }
        }

        // ---------- R-07: the history file ----------

        private static BuildingSnapshot Lot(int index, float x, float z, float users = 50f, Category category = Category.Education)
        {
            return new BuildingSnapshot { LotIndex = index, Category = category, IsBuilt = true, IsOpen = true, Users = users, Capacity = 100f, X = x, Z = z };
        }

        [Fact]
        public void ALotThatMovedToTheSameIndexStartsANewHistory()
        {
            var history = new UsageHistory();
            history.RecordMonth(new[] { Lot(7, 100.2f, 50.4f, 10f) });
            history.RecordMonth(new[] { Lot(7, 100.4f, 49.6f, 20f) });   // The same rounded position: the same lot
            Assert.Equal(2, history.SamplesOf(7).Count);

            history.RecordMonth(new[] { Lot(7, 300f, 50f, 30f) });   // Another place with the index of the old one: new history
            Assert.Single(history.SamplesOf(7));
            Assert.Equal(30f, history.SamplesOf(7)[0].Users);
        }

        [Fact]
        public void FillIgnoresTheHistoryOfAnotherPosition()
        {
            var history = new UsageHistory();
            history.RecordMonth(new[] { Lot(1, 10f, 10f, 10f) });
            history.RecordMonth(new[] { Lot(1, 10f, 10f, 20f) });
            BuildingSnapshot same = Lot(1, 10f, 10f, 30f);
            BuildingSnapshot other = Lot(1, 999f, 10f, 30f);
            history.Fill(new[] { same, other });
            Assert.True(same.Trend.Known);
            Assert.False(other.Trend.Known);
        }

        [Fact]
        public void AFileWithoutPositionsIsAcceptedAndGetsThePositionAtTheNextMonth()
        {
            var history = new UsageHistory();
            history.Restore(3, Category.Education, new[] { new UsageSample(10f, 100f), new UsageSample(20f, 100f) });
            Assert.Null(history.PositionOf(3));

            BuildingSnapshot b = Lot(3, 40f, 60f, 30f);
            history.Fill(new[] { b });
            Assert.True(b.Trend.Known);

            history.RecordMonth(new[] { b });
            Assert.Equal(3, history.SamplesOf(3).Count);
            Assert.Equal((40, 60), history.PositionOf(3));
        }

        [Fact]
        public void RestoredPositionIsUsedForTheIdentity()
        {
            var history = new UsageHistory();
            history.Restore(3, Category.Education, new[] { new UsageSample(10f, 100f), new UsageSample(20f, 100f) }, (40, 60));
            BuildingSnapshot far = Lot(3, 400f, 60f);
            history.Fill(new[] { far });
            Assert.False(far.Trend.Known);
        }

        [Theory]
        [InlineData(float.NaN, 100f)]
        [InlineData(10f, float.NaN)]
        [InlineData(-1f, 100f)]
        [InlineData(10f, -5f)]
        [InlineData(float.PositiveInfinity, 100f)]
        public void ASampleThatIsNotValidDropsTheWholeList(float users, float capacity)
        {
            var history = new UsageHistory();
            history.Restore(1, Category.Education, new[] { new UsageSample(10f, 100f), new UsageSample(users, capacity) });
            Assert.Empty(history.SamplesOf(1));
            Assert.Equal(0, history.Count);
        }

        [Fact]
        public void ATooLongListOrABadCategoryOrLotIsDropped()
        {
            var history = new UsageHistory();
            history.Restore(1, Category.Education, Enumerable.Repeat(new UsageSample(1f, 2f), UsageHistory.MaxSamples + 1));
            history.Restore(2, (Category)99, new[] { new UsageSample(1f, 2f) });
            history.Restore(-4, Category.Education, new[] { new UsageSample(1f, 2f) });
            Assert.Equal(0, history.Count);
        }

        [Fact]
        public void TheValidationRulesOfTheFile()
        {
            Assert.True(HistoryValidation.IsValidList(10000));
            Assert.False(HistoryValidation.IsValidList(10001));
            Assert.False(HistoryValidation.IsValidList(-1));
            Assert.True(HistoryValidation.IsValidCity(1000, 5000.0, 4000.0, -300.0, -9000.0));   // The cash flow and the balance may be negative
            Assert.False(HistoryValidation.IsValidCity(-1, 5000.0, 4000.0, 0.0, 0.0));
            Assert.False(HistoryValidation.IsValidCity(1, double.NaN, 4000.0, 0.0, 0.0));
            Assert.False(HistoryValidation.IsValidCity(1, 1.0, -4.0, 0.0, 0.0));
            Assert.False(HistoryValidation.IsValidCity(1, 1.0, 4.0, double.PositiveInfinity, 0.0));
            Assert.Equal(0, HistoryValidation.Round(float.NaN));
            Assert.Equal(13, HistoryValidation.Round(12.6f));
        }

        [Fact]
        public void TheNetworkHistoryRestoresWithTheForecast()
        {
            var network = new NetworkHistory();
            var samples = new[] { new UsageSample(70f, 96f), new UsageSample(75f, 96f), new UsageSample(80f, 96f), new UsageSample(85f, 96f) };
            network.Restore(Category.Energy, samples);
            Assert.Equal(4, network.SamplesOf(Category.Energy).Count);
            Assert.True(network.MonthsToCritical().ContainsKey(Category.Energy));

            network.Restore(Category.Water, new[] { new UsageSample(float.NaN, 96f) });   // Damaged: ignored
            network.Restore(Category.Education, samples);                                // Not a network: ignored
            Assert.Empty(network.SamplesOf(Category.Water));
            Assert.Empty(network.SamplesOf(Category.Education));
        }

        // ---------- R-08: settings save ----------

        [Fact]
        public void TheSaveWaitsHalfASecondAfterTheLastChange()
        {
            var save = new SaveDebounce();
            Assert.False(save.IsDue(0f));
            save.Request(1f);
            Assert.False(save.IsDue(1.4f));
            save.Request(1.4f);                // Another change: the wait starts again
            Assert.False(save.IsDue(1.8f));
            Assert.True(save.IsDue(1.95f));
            Assert.True(save.Take());
            Assert.False(save.IsDue(5f));
            Assert.False(save.Take());
        }

        [Fact]
        public void ALongBurstStillSaves()
        {
            var save = new SaveDebounce();
            for (float t = 0f; t < 3.2f; t += 0.2f)
            {
                save.Request(t);
            }
            Assert.True(save.IsDue(3.0f + 0.2f));
        }

        [Fact]
        public void AFlushTakesThePendingSaveAtOnce()
        {
            var save = new SaveDebounce();
            save.Request(10f);
            Assert.True(save.Pending);
            Assert.True(save.Take());
            Assert.False(save.Pending);
        }
    }
}
