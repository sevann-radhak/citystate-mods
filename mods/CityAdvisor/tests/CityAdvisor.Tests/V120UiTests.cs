using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part A: bus depots read as "7/7" and take their colour from the fleet of the city.</summary>
    public class V120UiTests
    {
        private static BuildingSnapshot Depot(int inUse, int size, int lot = 1, bool open = true)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Transport, TypeName = "Bus Depot", IsBuilt = true, IsOpen = open,
                IsFleet = true, FleetInUse = inUse, FleetSize = size,
            };
        }

        private static ProblemTexts Texts(string language = "English")
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return new ProblemTexts(f);
        }

        private static CityReport Analyze(CityState city, params BuildingSnapshot[] depots) =>
            new CityAnalyzer(DiagnosisEngine.Default).Analyze(depots, city);

        [Fact]
        public void ADepotChipShowsBusesInUseOverBuses()
        {
            CityReport report = Analyze(TestData.Calm(), Depot(7, 7));
            Assert.Equal("7/7", Texts().Chip(report.Buildings[0]));
        }

        [Fact]
        public void AClosedDepotStillSaysNoService()
        {
            CityReport report = Analyze(TestData.Calm(), Depot(0, 7, open: false));
            Assert.Equal("No service", Texts().Chip(report.Buildings[0]));
        }

        [Fact]
        public void AnotherBuildingStillShowsItsUsagePercent()
        {
            var school = new BuildingSnapshot
            {
                Category = Category.Education, IsBuilt = true, IsOpen = true, Users = 50f, Capacity = 100f, Workers = 10f, Jobs = 10f,
                FundingPercent = 100f, PeoplePerUnit = 1f,
            };
            CityReport report = Analyze(TestData.Calm(), school);
            Assert.Equal("50 %", Texts().Chip(report.Buildings[0]));
        }

        [Fact]
        public void AFullDepotHasNoSolutionLine()
        {
            CityReport report = Analyze(TestData.Calm(), Depot(7, 7));
            Diagnosis d = report.Buildings[0].Diagnosis;
            Assert.Equal(ProblemId.DepotFull, d.Problem);
            Assert.Equal(string.Empty, Texts().Fix(d));
        }

        [Fact]
        public void AFullDepotSaysAllBusesAreOnTheLinesAndWhatOtherDepotsHaveFree()
        {
            CityReport report = Analyze(TestData.Calm(), Depot(7, 7, 1), Depot(1, 7, 2), Depot(3, 4, 3), Depot(0, 5, 4, open: false));
            string cause = Texts().Cause(report.Buildings[0].Diagnosis);
            Assert.Equal("All 7 buses are on the lines. 7 free in other depots.", cause);   // 6 + 1 free; the closed depot does not count
        }

        [Fact]
        public void AFullDepotWithNoFreeBusesElsewhereHasNoFreeLine()
        {
            CityReport report = Analyze(TestData.Calm(), Depot(7, 7, 1), Depot(3, 3, 2));
            Assert.Equal("All 7 buses are on the lines.", Texts().Cause(report.Buildings[0].Diagnosis));
        }

        [Theory]
        [InlineData(Severity.Ok, UsageLevel.Good)]
        [InlineData(Severity.Watch, UsageLevel.Watch)]
        [InlineData(Severity.Warning, UsageLevel.Full)]
        [InlineData(Severity.Critical, UsageLevel.Over)]
        public void DepotColourFollowsTheFleetLevelNotItsOwnUsage(Severity fleet, UsageLevel expected)
        {
            Assert.Equal(expected, FleetColour.LevelOf(Depot(7, 7), fleet));   // 100 % of its own buses, whatever the level
        }

        [Fact]
        public void OnlyAnOpenDepotHasAFleetColour()
        {
            Assert.Equal(UsageLevel.Closed, FleetColour.LevelOf(Depot(0, 7, open: false), Severity.Ok));
            Assert.Equal(UsageLevel.Closed, FleetColour.LevelOf(new BuildingSnapshot { IsOpen = true }, Severity.Critical));
        }

        [Theory]
        [InlineData(3, 10, Severity.Ok)]
        [InlineData(9, 10, Severity.Watch)]
        [InlineData(10, 10, Severity.Warning)]
        [InlineData(12, 10, Severity.Critical)]
        public void TheReportCarriesTheFleetLevel(int needed, int buses, Severity expected)
        {
            var city = new CityState { LinesBusesNeeded = needed, DepotBuses = buses };
            Assert.Equal(expected, Analyze(city, Depot(buses, buses)).FleetLevel);
        }

        [Fact]
        public void EveryLanguageKeepsTheDepotTextsWithOnePlaceholder()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                var texts = LocFiles.Load(file);
                Assert.DoesNotContain("{1}", texts[ProblemKeys.Cause(ProblemId.DepotFull)]);
                Assert.Contains("{0}", texts[TextKeys.CauseDepotFullFree]);
                Assert.Equal("{0}/{1}", texts[TextKeys.ChipBuses]);
            }
        }

        [Fact]
        public void TheRemovedKeysAreInNoLanguageFile()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                var keys = LocFiles.Load(file).Keys.ToList();
                Assert.DoesNotContain("cityadvisor.action.showVehicles", keys);
                Assert.DoesNotContain("cityadvisor.tab.city", keys);
                Assert.DoesNotContain("cityadvisor.detail.noProblem", keys);
                Assert.DoesNotContain("cityadvisor.detail.noAction", keys);
            }
        }
    }
}
