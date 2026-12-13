using System.Linq;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Rules;
using Xunit;

namespace ServiceFinder.Tests
{
    public class GrouperTests
    {
        private static CityReport Analyze(CityState city, params BuildingSnapshot[] buildings)
        {
            return new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, city);
        }

        [Fact]
        public void SameProblemInSameCategoryBecomesOneGroup()
        {
            CityReport report = Analyze(new CityState(),
                TestData.Open(users: 110f, capacity: 100f),
                TestData.Open(users: 120f, capacity: 100f),
                TestData.Open(Category.Health, users: 120f, capacity: 100f));

            ProblemGroup education = report.Problems.Single(g => g.Category == Category.Education);
            Assert.Equal(2, education.Buildings.Count);
            Assert.Equal(230f, education.TotalUsers);
            Assert.Equal(200f, education.TotalCapacity);
        }

        [Fact]
        public void CriticalGroupsComeFirst()
        {
            CityReport report = Analyze(new CityState(),
                TestData.Open(users: 96f, capacity: 100f),
                TestData.Open(users: 110f, capacity: 100f));

            Assert.Equal(Severity.Critical, report.Problems.First().Severity);
        }

        [Fact]
        public void OverloadedNetworkAddsOneCriticalGroup()
        {
            var gas = TestData.Open(Category.Energy);
            CityReport report = Analyze(new CityState { PowerLoad = 1.2f }, gas);

            ProblemGroup network = report.Problems.Single(g => g.IsNetwork);
            Assert.Equal(ProblemId.NetworkOverloaded, network.Problem);
            Assert.Equal(Severity.Critical, network.Severity);
            Assert.Equal(Category.Energy, network.Category);
        }

        [Fact]
        public void NetworkBelowLimitHasNoGroup()
        {
            CityReport report = Analyze(new CityState { WaterLoad = 0.9f }, TestData.Open(Category.Water));
            Assert.DoesNotContain(report.Problems, g => g.IsNetwork);
        }

        [Fact]
        public void NetworkNearLimitIsWarning()
        {
            CityReport report = Analyze(new CityState { WasteLoad = 0.96f }, TestData.Open(Category.Waste));
            ProblemGroup network = report.Problems.Single(g => g.IsNetwork);
            Assert.Equal(ProblemId.NetworkNearLimit, network.Problem);
            Assert.Equal(Severity.Warning, network.Severity);
        }

        [Fact]
        public void CategorySummaryCountsOpenUsersAndCapacity()
        {
            CityReport report = Analyze(new CityState(),
                TestData.Open(users: 30f, capacity: 100f),
                Clone(TestData.Open(users: 40f, capacity: 100f), isOpen: false));

            CategorySummary edu = report.Categories[(int)Category.Education];
            Assert.Equal(2, edu.Count);
            Assert.Equal(30f, edu.Users);
            Assert.Equal(100f, edu.Capacity);
            Assert.Equal(0.3f, edu.Usage, 3);
        }

        [Fact]
        public void OrdinalNumbersCountEachTypeInScanOrder()
        {
            var a = TestData.Open(); a = WithType(a, "School");
            var b = WithType(TestData.Open(), "School");
            var c = WithType(TestData.Open(), "Hospital");
            CityReport report = Analyze(new CityState(), a, b, c);

            Assert.Equal(new[] { 1, 2, 1 }, report.Buildings.Select(x => x.Ordinal).ToArray());
        }

        [Fact]
        public void PanelFilterKeepsOnlyTheCategory()
        {
            CityReport report = Analyze(new CityState(),
                TestData.Open(Category.Health),
                TestData.Open(Category.Education));

            Assert.Single(PanelQueries.BuildingsFor(report, Category.Health));
            Assert.Equal(2, PanelQueries.BuildingsFor(report, null).Count);
        }

        private static BuildingSnapshot WithType(BuildingSnapshot s, string type)
        {
            return new BuildingSnapshot
            {
                Category = s.Category, TypeName = type, IsBuilt = true, IsOpen = true,
                Users = s.Users, Capacity = s.Capacity, Workers = s.Workers, Jobs = s.Jobs,
                FundingPercent = s.FundingPercent, Floors = s.Floors, MaxFloors = s.MaxFloors,
            };
        }

        private static BuildingSnapshot Clone(BuildingSnapshot s, bool isOpen)
        {
            return new BuildingSnapshot
            {
                Category = s.Category, TypeName = s.TypeName, IsBuilt = s.IsBuilt, IsOpen = isOpen,
                Users = s.Users, Capacity = s.Capacity, Workers = s.Workers, Jobs = s.Jobs,
                FundingPercent = s.FundingPercent, Floors = s.Floors, MaxFloors = s.MaxFloors,
            };
        }
    }
}
