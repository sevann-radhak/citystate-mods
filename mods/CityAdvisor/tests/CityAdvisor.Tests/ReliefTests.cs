using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part B1: a relief building for full buildings that cannot grow any more.</summary>
    public class ReliefTests
    {
        private static readonly ServiceNumbers Numbers = new()
        {
            CapacityPerWorker = 10f, WorkersPerBlock = 10f, CostPerWorker = 100f, CostPerLot = 500f, FundingPercent = 100f, WageIndex = 1f,
        };

        private static BuildingSnapshot School(int lot, float users, float capacity, bool canExpand, float x = 0f, float z = 0f)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Education, Service = CoverageService.Elementary, Kind = ServiceKind.Elementary,
                TypeName = "Elementary School", IsBuilt = true, IsOpen = true, Users = users, Capacity = capacity, ExpectedCapacity = capacity,
                Workers = 10f, Jobs = 10f, FundingPercent = 100f, Floors = 3, MaxFloors = 3, GameCanExpand = canExpand, BlockCapacity = 100f,
                X = x, Z = z,
            };
        }

        /// <summary>Eleven homes of 10 students each, 1 km east of the school at lot 1, all using it.</summary>
        private static List<LotNeedSnapshot> FarHomes(int assigned = 1)
        {
            var homes = new List<LotNeedSnapshot>();
            for (int i = 0; i < 11; i++)
            {
                float x = 1000f + (i * 20f);
                homes.Add(new LotNeedSnapshot(100 + i, true, x, 0f, 0f,
                    new[] { new ServiceNeed(CoverageService.Elementary, 10f, assigned, x) }));
            }
            return homes;
        }

        private static (CapacityBalance Balance, CityReport Report) Setup(bool canExpand, List<LotNeedSnapshot> lots)
        {
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { School(1, 110f, 100f, canExpand) }, TestData.Calm(), lots);
            return (CapacityBalance.Of(CoverageService.Elementary, report.Buildings, lots, Numbers), report);
        }

        [Fact]
        public void AFullSchoolAtItsMaximumGetsABuildingNearItsHomes()
        {
            List<LotNeedSnapshot> lots = FarHomes();
            (CapacityBalance balance, _) = Setup(false, lots);

            ReliefPlan plan = ReliefPlanner.Plan(balance, ReliefPlanner.FullAtMax(balance), lots, Numbers, 1000f, 6);

            Assert.NotNull(plan);
            Assert.InRange(plan.Site.X, 1000f, 1200f);
            Assert.True(plan.UsersMoved > 0f);
            Assert.All(plan.Moves, m => Assert.True(m.UsageAfter < ReliefPlanner.TargetUsage));
            Assert.True(plan.Moves[0].UsageBefore > 1f);
            Assert.True(plan.Places >= plan.NewUsers);
        }

        [Fact]
        public void ASchoolThatCanExpandGetsNoReliefPlan()
        {
            List<LotNeedSnapshot> lots = FarHomes();
            (CapacityBalance balance, _) = Setup(true, lots);

            IReadOnlyList<BuildingReport> full = ReliefPlanner.FullAtMax(balance);

            Assert.Empty(full);
            Assert.Null(ReliefPlanner.Plan(balance, full, lots, Numbers, 1000f, 6));
        }

        [Fact]
        public void WhenNoSizeRelievesTheBuildingThereIsNoPlan()
        {
            List<LotNeedSnapshot> lots = FarHomes();
            (CapacityBalance balance, _) = Setup(false, lots);
            var tiny = new ServiceNumbers { CapacityPerWorker = 1f, WorkersPerBlock = 5f, CostPerWorker = 100f, CostPerLot = 500f };

            Assert.Null(ReliefPlanner.Plan(balance, ReliefPlanner.FullAtMax(balance), lots, tiny, 1000f, 2));
        }

        [Fact]
        public void HomesNextToTheSchoolLeaveNoSiteForARelief()
        {
            var lots = new List<LotNeedSnapshot>();
            for (int i = 0; i < 11; i++)
            {
                lots.Add(new LotNeedSnapshot(100 + i, true, 20f + i, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 1, 30f) }));
            }
            (CapacityBalance balance, _) = Setup(false, lots);

            Assert.Null(ReliefPlanner.Plan(balance, ReliefPlanner.FullAtMax(balance), lots, Numbers, 1000f, 6));
        }

        [Fact]
        public void TheDetailedForecastAgreesWithTheShortOne()
        {
            List<LotNeedSnapshot> lots = FarHomes();
            (CapacityBalance balance, _) = Setup(false, lots);

            ForecastResult result = AssignmentForecast.Run(CoverageService.Elementary, lots, balance.Open, 1100f, 0f, 100f, 100f);
            ForecastOutcome detailed = AssignmentForecast.RunDetailed(CoverageService.Elementary, lots, balance.Open, 1100f, 0f, 100f, 100f);

            Assert.Equal(result, detailed.Result);
            Assert.Equal(2, detailed.UsersBefore.Length);
            Assert.Equal(110f, detailed.UsersBefore[0]);
            Assert.True(detailed.UsersAfter[1] > 0f);
        }

        [Fact]
        public void TheGroupCardOfAFullSchoolAtItsMaximumProposesABuilding()
        {
            // Another school far away has room: the city as a whole is balanced, so only the full school has a problem.
            List<LotNeedSnapshot> lots = FarHomes();
            BuildingSnapshot full = School(1, 110f, 100f, canExpand: false);
            BuildingSnapshot roomy = School(2, 10f, 300f, canExpand: true, x: -3000f);
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { full, roomy }, TestData.Calm(), lots);
            var services = new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Elementary] = Numbers };

            IReadOnlyList<Advice> cards = new ServicesAdvisor().Evaluate(new CitySnapshot(report, new CityState { Population = 100000 }, services));

            Advice card = cards.Single(a => a.Group != null && a.Group.Problem == ProblemId.OverCapacity || a.Group != null && a.Group.Problem == ProblemId.Full);
            Assert.NotNull(card.Plan?.Relief);
            Assert.Equal(AdviceKeys.FixRelief, card.FixKey);
            Assert.Equal(CoverageService.Elementary, card.Service);

            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), s => "Elementary School");
            Assert.Contains("Elementary School", texts.Fix(card));
            Assert.DoesNotContain("cityadvisor.", texts.Note(card));
        }
    }
}
