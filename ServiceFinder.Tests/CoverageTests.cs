using System.Linq;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using ServiceFinder.src.Core.Rules;
using Xunit;

namespace ServiceFinder.Tests
{
    public class CoverageTests
    {
        private static LotNeedSnapshot Home(int index, params ServiceNeed[] needs)
        {
            return new LotNeedSnapshot(index, true, 0f, 0f, 0f, needs);
        }

        private static LotNeedSnapshot Shop(int index, params ServiceNeed[] needs)
        {
            return new LotNeedSnapshot(index, false, 0f, 0f, 0f, needs);
        }

        private static LotNeedSnapshot At(int index, float x, float z, params ServiceNeed[] needs)
        {
            return new LotNeedSnapshot(index, true, x, 0f, z, needs);
        }

        private static ServiceNeed Need(CoverageService service, float users = 10f, int assigned = 1, float meters = 100f)
        {
            return new ServiceNeed(service, users, assigned, meters);
        }

        private static ServiceNeed Uncovered(CoverageService service, float users = 10f)
        {
            return Need(service, users, -1, -1f);
        }

        private static ServiceNeed Far(CoverageService service, float meters = 450f)
        {
            return Need(service, 10f, 2, meters);
        }

        private static ServiceCoverage OnlyGroup(params LotNeedSnapshot[] lots)
        {
            return CoverageAnalyzer.Analyze(lots, true).Single();
        }

        private static CoverageTexts EnglishTexts(string nameOfAnyService = "Police Station")
        {
            var source = new TestData.DictionarySource(LocFiles.Load("English.json"));
            var formatter = new TextFormatter(source);
            formatter.SetLanguage("English");
            return new CoverageTexts(formatter, _ => nameOfAnyService);
        }

        // ---- Analyzer ----

        [Fact]
        public void LotWithoutAnyBuildingIsAnUncoveredCriticalGroup()
        {
            ServiceCoverage group = OnlyGroup(Home(1, Uncovered(CoverageService.Elementary)));

            Assert.Equal(CoverageGap.Uncovered, group.Gap);
            Assert.Equal(Severity.Critical, group.Severity);
            Assert.Equal(CoverageService.Elementary, group.Service);
            Assert.Equal(Category.Education, group.Category);
            Assert.Single(group.Lots);
            Assert.Equal("coverage|Elementary|Uncovered|homes", group.Key);
        }

        [Fact]
        public void LotFartherThanFourHundredMetresIsAFarWarning()
        {
            ServiceCoverage group = OnlyGroup(Home(1, Far(CoverageService.Hospital, 450f)));

            Assert.Equal(CoverageGap.Far, group.Gap);
            Assert.Equal(Severity.Warning, group.Severity);
            Assert.Equal(Category.Health, group.Category);
            Assert.Equal("coverage|Hospital|Far|homes", group.Key);
        }

        [Fact]
        public void ExactlyFourHundredMetresIsNotFar()
        {
            var lots = new[] { Home(1, Need(CoverageService.Elementary, 10f, 2, 400f)) };

            Assert.Empty(CoverageAnalyzer.Analyze(lots, true));
        }

        [Fact]
        public void JustOverFourHundredMetresIsFar()
        {
            ServiceCoverage group = OnlyGroup(Home(1, Need(CoverageService.Elementary, 10f, 2, 400.5f)));
            Assert.Equal(CoverageGap.Far, group.Gap);
        }

        [Fact]
        public void LotWithNearbyBuildingIsNotListed()
        {
            var lots = new[] { Home(1, Need(CoverageService.Elementary, 10f, 3, 120f)) };

            Assert.Empty(CoverageAnalyzer.Analyze(lots, true));
        }

        [Fact]
        public void NeedWithNoDemandIsIgnored()
        {
            var lots = new[] { Home(1, Uncovered(CoverageService.Elementary, users: 0f)) };

            Assert.Empty(CoverageAnalyzer.Analyze(lots, true));
        }

        [Fact]
        public void FireIsIgnoredWithoutFireStations()
        {
            var lots = new[] { Home(1, Uncovered(CoverageService.Fire)) };

            Assert.Empty(CoverageAnalyzer.Analyze(lots, false));
            Assert.Single(CoverageAnalyzer.Analyze(lots, true));
        }

        [Fact]
        public void HomesAndBusinessesAreSeparated()
        {
            var lots = new[]
            {
                Home(1, Uncovered(CoverageService.Police)),
                Shop(2, Uncovered(CoverageService.Police)),
            };

            var groups = CoverageAnalyzer.Analyze(lots, true);

            Assert.Equal(2, groups.Count);
            Assert.True(groups[0].IsResidential);
            Assert.False(groups[1].IsResidential);
            Assert.Equal("coverage|Police|Uncovered|businesses", groups[1].Key);
        }

        [Fact]
        public void CentroidIsTheAverageOfTheLots()
        {
            ServiceCoverage group = OnlyGroup(
                At(1, 0f, 0f, Uncovered(CoverageService.Elementary)),
                At(2, 10f, 20f, Uncovered(CoverageService.Elementary)));

            Assert.Equal(5f, group.CentroidX);
            Assert.Equal(0f, group.CentroidY);
            Assert.Equal(10f, group.CentroidZ);
        }

        [Fact]
        public void GroupsComeUncoveredFirstThenByServiceThenHomesFirst()
        {
            var lots = new[]
            {
                Home(1, Far(CoverageService.Hospital), Uncovered(CoverageService.Elementary)),
                Home(2, Uncovered(CoverageService.Hospital)),
            };

            var order = CoverageAnalyzer.Analyze(lots, true)
                .Select(g => (g.Gap, g.Service))
                .ToList();

            Assert.Equal(new[]
            {
                (CoverageGap.Uncovered, CoverageService.Elementary),
                (CoverageGap.Uncovered, CoverageService.Hospital),
                (CoverageGap.Far, CoverageService.Hospital),
            }, order);
        }

        // ---- Catchment ----

        [Fact]
        public void CatchmentHasOnlyTheLotsOfThatBuildingAndServiceNearestFirst()
        {
            var lots = new[]
            {
                Home(1, Need(CoverageService.Elementary, 30f, 7, 300f)),
                Home(2, Need(CoverageService.Elementary, 20f, 7, 100f)),
                Home(3, Need(CoverageService.Elementary, 50f, 8, 50f)),
                Home(4, Need(CoverageService.HighSchool, 40f, 7, 10f)),
                Home(5, Need(CoverageService.Elementary, 0f, 7, 5f)),
                Home(7, Need(CoverageService.Elementary, 10f, 7, 450f)),
            };

            Catchment area = Catchment.Of(lots, 7, CoverageService.Elementary);

            Assert.Equal(3, area.Count);
            Assert.Equal(new[] { 2, 1, 7 }, area.Lots.Select(s => s.Lot.LotIndex));
            Assert.Equal(60f, area.Users);
            Assert.Equal(850f / 3f, area.AverageMeters, 3);
            Assert.Equal(450f, area.FarthestMeters);
            Assert.Equal(1, area.BeyondCount);
        }

        [Fact]
        public void EmptyCatchmentIsAllZero()
        {
            Catchment area = Catchment.Of(new[] { Home(1, Need(CoverageService.Elementary, 10f, 3, 50f)) }, 7, CoverageService.Elementary);

            Assert.Equal(0, area.Count);
            Assert.Empty(area.Lots);
            Assert.Equal(0f, area.Users);
            Assert.Equal(0f, area.AverageMeters);
            Assert.Equal(0f, area.FarthestMeters);
            Assert.Equal(0, area.BeyondCount);
        }

        [Fact]
        public void CatchmentOfNoBuildingIsEmpty()
        {
            var lots = new[] { Home(1, Need(CoverageService.Elementary, 10f, -1, -1f)) };

            Assert.Equal(0, Catchment.Of(lots, -1, CoverageService.Elementary).Count);
        }

        // ---- Panel and analyzer integration ----

        [Fact]
        public void CoverageForFiltersByCategory()
        {
            var lots = new[]
            {
                Home(1, Uncovered(CoverageService.Elementary)),
                Home(2, Uncovered(CoverageService.Hospital)),
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default)
                .Analyze(System.Array.Empty<BuildingSnapshot>(), new CityState(), lots);

            ServiceCoverage health = Assert.Single(PanelQueries.CoverageFor(report, Category.Health));
            Assert.Equal(CoverageService.Hospital, health.Service);
            Assert.Equal(2, PanelQueries.CoverageFor(report, null).Count);
        }

        [Fact]
        public void CityAnalyzerWithoutLotNeedsHasNoCoverage()
        {
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default)
                .Analyze(new[] { TestData.Open() }, new CityState());

            Assert.Empty(report.Coverage);
            Assert.Empty(report.LotNeeds);
            Assert.Single(report.Buildings);
        }

        [Fact]
        public void CityAnalyzerWithLotNeedsFillsCoverageAndKeepsTheNeeds()
        {
            var lots = new[] { Home(1, Uncovered(CoverageService.Fire)) };

            CityReport withoutFire = new CityAnalyzer(DiagnosisEngine.Default)
                .Analyze(System.Array.Empty<BuildingSnapshot>(), new CityState(), lots);
            CityReport withFire = new CityAnalyzer(DiagnosisEngine.Default)
                .Analyze(System.Array.Empty<BuildingSnapshot>(), new CityState { HasFireBuildings = true }, lots);

            Assert.Empty(withoutFire.Coverage);
            Assert.Single(withFire.Coverage);
            Assert.Equal(lots.Length, withFire.LotNeeds.Count);
        }

        [Fact]
        public void EachServiceBelongsToItsPanelCategory()
        {
            Assert.Equal(Category.Education, CoverageService.Elementary.Category());
            Assert.Equal(Category.Education, CoverageService.HighSchool.Category());
            Assert.Equal(Category.Education, CoverageService.University.Category());
            Assert.Equal(Category.Health, CoverageService.Hospital.Category());
            Assert.Equal(Category.Security, CoverageService.Police.Category());
            Assert.Equal(Category.Security, CoverageService.Fire.Category());
        }

        // ---- Texts ----

        [Fact]
        public void HomesTitleIsWrittenWithCountAndServiceNameInEnglish()
        {
            ServiceCoverage group = OnlyGroup(Home(1, Uncovered(CoverageService.Elementary)), Home(2, Uncovered(CoverageService.Elementary)));

            Assert.Equal("2 homes without Police Station", EnglishTexts().Title(group));
        }

        [Fact]
        public void FarBusinessesTitleSaysOverFourHundredMetres()
        {
            ServiceCoverage group = OnlyGroup(Shop(1, Far(CoverageService.Police)), Shop(2, Far(CoverageService.Police)), Shop(3, Far(CoverageService.Police)));

            Assert.Equal("3 businesses far from Police Station (over 400 m)", EnglishTexts().Title(group));
        }

        [Fact]
        public void CauseAndFixDependOnTheGap()
        {
            CoverageTexts texts = EnglishTexts();
            ServiceCoverage uncovered = OnlyGroup(Home(1, Uncovered(CoverageService.Elementary)));
            ServiceCoverage far = OnlyGroup(Home(1, Far(CoverageService.Elementary)));

            Assert.Equal("No building of this type is working in the city.", texts.Cause(uncovered));
            Assert.Equal("Build one near the marked area, or reopen a closed one.", texts.Fix(uncovered));
            Assert.Equal("Their assigned building is more than 400 m away.", texts.Cause(far));
            Assert.Equal("Build another one closer to them.", texts.Fix(far));
        }
    }
}
