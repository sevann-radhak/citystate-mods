using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    public class RulesTests
    {
        private static readonly DiagnosisEngine Engine = DiagnosisEngine.Default;

        [Fact]
        public void HealthyOpenBuildingHasNoProblem()
        {
            Diagnosis d = Engine.Diagnose(TestData.Open(users: 50f, capacity: 100f), TestData.Calm());
            Assert.Equal(Severity.Ok, d.Severity);
            Assert.Equal(ProblemId.None, d.Problem);
        }

        [Fact]
        public void UnbuiltBuildingIsAbandoned()
        {
            var b = new BuildingSnapshot { Category = Category.Health, IsBuilt = false };
            Diagnosis d = Engine.Diagnose(b, TestData.Calm());
            Assert.Equal(ProblemId.Abandoned, d.Problem);
            Assert.Equal(Severity.Critical, d.Severity);
        }

        [Fact]
        public void ConstructionIsInformationalNotAProblem()
        {
            var b = new BuildingSnapshot { Category = Category.Health, IsConstructing = true };
            Diagnosis d = Engine.Diagnose(b, TestData.Calm());
            Assert.Equal(Severity.Info, d.Severity);
            Assert.Equal(ProblemId.UnderConstruction, d.Problem);
        }

        [Fact]
        public void BankruptCityClosesServicesBeforeOtherChecks()
        {
            var b = TestData.Open();
            b = Clone(b, isOpen: false, roadlessPasses: 9);
            Diagnosis d = Engine.Diagnose(b, new CityState { IsBankrupt = true });
            Assert.Equal(ProblemId.Bankrupt, d.Problem);
        }

        [Fact]
        public void BankruptcyDoesNotCloseUtilities()
        {
            var b = Clone(TestData.Open(Category.Energy), isOpen: false);
            Diagnosis d = Engine.Diagnose(b, new CityState { IsBankrupt = true });
            Assert.Equal(ProblemId.SwitchedOff, d.Problem);
        }

        [Theory]
        [InlineData(4, ProblemId.NoRoadRisk)]   // 1.2.1 (G-04): the risk shows from the first check
        [InlineData(5, ProblemId.NoRoad)]
        public void RoadlessBuildingIsBlockedAtFiveChecks(int passes, ProblemId expected)
        {
            var b = Clone(TestData.Open(), isOpen: false, roadlessPasses: passes);
            Assert.Equal(expected, Engine.Diagnose(b, TestData.Calm()).Problem);
        }

        [Fact]
        public void FloodedClosedBuildingIsFlooded()
        {
            var b = Clone(TestData.Open(), isOpen: false, floodChecks: 5);
            Assert.Equal(ProblemId.Flooded, Engine.Diagnose(b, TestData.Calm()).Problem);
        }

        [Fact]
        public void OpenBuildingWithJobsButNoWorkersIsCritical()
        {
            var b = Clone(TestData.Open(), workers: 0f, jobs: 8f);
            Diagnosis d = Engine.Diagnose(b, TestData.Calm());
            Assert.Equal(ProblemId.NoWorkers, d.Problem);
            Assert.Equal(Severity.Critical, d.Severity);
        }

        [Fact]
        public void OverCapacityIsCriticalAndTellsIfItCanExpand()
        {
            var b = Clone(TestData.Open(users: 130f, capacity: 100f), floors: 1, maxFloors: 3);
            Diagnosis d = Engine.Diagnose(b, TestData.Calm());
            Assert.Equal(ProblemId.OverCapacity, d.Problem);
            Assert.Equal(Severity.Critical, d.Severity);
            Assert.True(d.CanExpand);
        }

        [Fact]
        public void OverCapacityAtMaxFloorsCannotExpand()
        {
            var b = Clone(TestData.Open(users: 110f, capacity: 100f), floors: 3, maxFloors: 3);
            Assert.False(Engine.Diagnose(b, TestData.Calm()).CanExpand);
        }

        [Fact]
        public void UsageExactlyAtOverCapacityIsNotOver()
        {
            // 1.1.0: from 100 % the building is "full" (a warning); only 120 % and more is "saturated".
            var b = TestData.Open(users: 105f, capacity: 100f);
            Assert.Equal(ProblemId.Full, Engine.Diagnose(b, TestData.Calm()).Problem);
        }

        [Fact]
        public void NearlyFullIsWarning()
        {
            var b = TestData.Open(users: 95f, capacity: 100f);
            Diagnosis d = Engine.Diagnose(b, TestData.Calm());
            Assert.Equal(ProblemId.NearlyFull, d.Problem);
            Assert.Equal(Severity.Warning, d.Severity);
        }

        [Fact]
        public void TooFewWorkersIsWatchBelowEightyPercentAndWarningBelowFifty()
        {
            Diagnosis seventy = Engine.Diagnose(Clone(TestData.Open(), workers: 7f, jobs: 10f), TestData.Calm());
            Assert.Equal(ProblemId.FewWorkers, seventy.Problem);
            Assert.Equal(Severity.Watch, seventy.Severity);

            Diagnosis forty = Engine.Diagnose(Clone(TestData.Open(), workers: 4f, jobs: 10f), TestData.Calm());
            Assert.Equal(ProblemId.FewWorkers, forty.Problem);
            Assert.Equal(Severity.Warning, forty.Severity);
        }

        [Fact]
        public void EightyPercentStaffingIsEnough()
        {
            var b = Clone(TestData.Open(), workers: 8f, jobs: 10f);
            Assert.Equal(ProblemId.None, Engine.Diagnose(b, TestData.Calm()).Problem);
        }

        [Fact]
        public void OpenUtilityIsOkEvenWithHighOwnUsage()
        {
            var b = TestData.Open(Category.Energy, users: 500f, capacity: 10f);
            Assert.Equal(Severity.Ok, Engine.Diagnose(b, new CityState { PowerLoad = 0.5f }).Severity);
        }

        [Fact]
        public void EngineUsesTheFirstRuleThatApplies()
        {
            var engine = new DiagnosisEngine(new IDiagnosisRule[] { new AbandonedRule(), new SwitchedOffRule() });
            var b = new BuildingSnapshot { Category = Category.Health, IsBuilt = false, IsOpen = false };
            Assert.Equal(ProblemId.Abandoned, engine.Diagnose(b, TestData.Calm()).Problem);
        }

        [Fact]
        public void EngineWithNoRulesReturnsOk()
        {
            var engine = new DiagnosisEngine(new IDiagnosisRule[0]);
            Assert.Equal(Severity.Ok, engine.Diagnose(TestData.Open(), TestData.Calm()).Severity);
        }

        private static BuildingSnapshot Clone(BuildingSnapshot s, bool? isOpen = null, int? roadlessPasses = null,
            int? floodChecks = null, float? workers = null, float? jobs = null, float? users = null,
            float? capacity = null, int? floors = null, int? maxFloors = null)
        {
            return new BuildingSnapshot
            {
                Category = s.Category,
                TypeName = s.TypeName,
                IsBuilt = s.IsBuilt,
                IsOpen = isOpen ?? s.IsOpen,
                IsConstructing = s.IsConstructing,
                IsUpgrading = s.IsUpgrading,
                IsVacant = s.IsVacant,
                Users = users ?? s.Users,
                Capacity = capacity ?? s.Capacity,
                Workers = workers ?? s.Workers,
                Jobs = jobs ?? s.Jobs,
                FundingPercent = s.FundingPercent,
                Floors = floors ?? s.Floors,
                MaxFloors = maxFloors ?? s.MaxFloors,
                RoadlessPasses = roadlessPasses ?? s.RoadlessPasses,
                FloodChecks = floodChecks ?? s.FloodChecks,
            };
        }
    }
}
