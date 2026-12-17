using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part B2: why some buildings have low security, and what lowers the crime.</summary>
    public class CrimeTests
    {
        private static CrimeInput Lot(int index, float x, float security = 10f, int occupants = 1200, float education = 5f, float target = 60f,
            int policeLot = 9, float policeQuality = 100f, bool home = true, float resilience = 0.3f, float radius = 32f)
        {
            return new CrimeInput
            {
                LotIndex = index, X = x, Z = 0f, Radius = radius, Occupants = occupants, IsHome = home, Resilience = resilience,
                Education = education, EducationTarget = target, PoliceLot = policeLot, PoliceQuality = policeQuality, PoliceUsage = 0.6f,
                Security = security,
                Elementary = new SchoolLink(3, 90f, 0.8f, 90f), HighSchool = new SchoolLink(4, 90f, 0.8f, 90f),
            };
        }

        // ---------- 1. The formula ----------

        [Theory]
        [InlineData(0f, 0.95f)]
        [InlineData(60f, 0.65f)]
        [InlineData(100f, 0.45f)]
        public void VGrowsWithLowEducation(float education, float expected)
        {
            Assert.Equal(expected, CrimeMath.V(0.3f, education), 3);
        }

        [Fact]
        public void EmissionIsVSquaredTimesOccupantsLessThePolice()
        {
            CrimeInput c = Lot(1, 0f, occupants: 450, policeQuality: 100f);

            float without = CrimeMath.Emission(c, 0f, false, 0f);
            float best = CrimeMath.Emission(c, 0f, 100f);

            Assert.Equal(0.95f * 0.95f * 450f / 225f, without, 3);
            Assert.Equal(without * 0.25f, best, 3);
            Assert.Equal(without, CrimeMath.Emission(Lot(1, 0f, occupants: 450, policeLot: -1), 0f, 100f), 3);
            Assert.True(CrimeMath.Emission(c, 60f, 100f) < CrimeMath.Emission(c, 0f, 100f) * 0.5f);
        }

        [Fact]
        public void WithoutAUniversityTheEducationTargetStopsAtEighty()
        {
            var best = new SchoolLink(1, 100f, 0.5f, 100f);
            var none = new SchoolLink(-1, 0f, 0f, 0f);

            Assert.Equal(80f, CrimeMath.EducationTarget(best, best, none), 3);
            Assert.Equal(100f, CrimeMath.EducationTarget(best, best, best), 3);
        }

        // ---------- 2. Zones ----------

        [Fact]
        public void LotsLessThan250MetresApartMakeOneZone()
        {
            CrimeOutlook outlook = CrimeOutlook.Evaluate(new[] { Lot(1, 0f), Lot(2, 200f) });

            Assert.Single(outlook.Zones);
            Assert.Equal(2, outlook.Zones[0].Members.Count);
            Assert.Equal(2, outlook.AtRiskCount);
        }

        [Fact]
        public void LotsFarApartMakeTwoZones()
        {
            CrimeOutlook outlook = CrimeOutlook.Evaluate(new[] { Lot(1, 0f), Lot(2, 400f) });

            Assert.Equal(2, outlook.Zones.Count);
        }

        [Fact]
        public void NoLotAtRiskIsEmpty()
        {
            CrimeOutlook outlook = CrimeOutlook.Evaluate(new[] { Lot(1, 0f, security: 80f), Lot(2, 100f, security: 36f) });

            Assert.Same(CrimeOutlook.Empty, outlook);
            Assert.Equal(Severity.Ok, outlook.Level);
        }

        [Fact]
        public void BelowTwentyIsAWarningAndBelowThirtyFiveIsWatch()
        {
            Assert.Equal(Severity.Warning, CrimeOutlook.Evaluate(new[] { Lot(1, 0f, security: 19f) }).Zones[0].Level);
            Assert.Equal(Severity.Watch, CrimeOutlook.Evaluate(new[] { Lot(1, 0f, security: 30f) }).Zones[0].Level);
        }

        // ---------- 3. Steps ----------

        private static CrimeClasses Classes(float low = 0.3f, float middle = 0.6f) =>
            new(new Dictionary<int, float> { [0] = low, [1] = middle }, 0, 1);

        [Fact]
        public void NewTowersFirstWaitForTheEducationToRise()
        {
            CrimeZone zone = CrimeOutlook.Evaluate(new[] { Lot(1, 0f, education: 5f, target: 60f, policeQuality: 100f) }, Classes()).Zones[0];

            Assert.Equal(CrimeAction.Wait, zone.Steps[0].Action);
            Assert.True(zone.Steps[0].Cut > 0.4f);
            Assert.Equal(new object[] { 5, 60 }, zone.Steps[0].Args.ToArray());
            Assert.True(zone.Steps.Zip(zone.Steps.Skip(1), (x, y) => x.Cut >= y.Cut).All(ok => ok));
            Assert.True(zone.PoliceAtBest);
            Assert.True(zone.SecurityAfter > zone.MinSecurity);
        }

        [Fact]
        public void AFullSchoolIsOnlyAStepWhenItsRoomMattersAtLeastFivePercent()
        {
            // A school at utilization 97 (103 %): 3 points of quality, a small cut: dropped. At 60 (140 %) it matters.
            CrimeInput Tower(float utilization) => Lot(1, 0f, education: 60f, target: 60f) with
            {
                Elementary = new SchoolLink(3, 60f, 1.4f, 90f, Base: 60f, Utilization: utilization),
                HighSchool = new SchoolLink(4, 90f, 0.8f, 90f, Base: 90f),
                EducationTarget = 0f,
            };
            CrimeInput low = Tower(97f) with { EducationTarget = CrimeMath.EducationTarget(Tower(97f).Elementary, Tower(97f).HighSchool, new SchoolLink(-1, 0f, 0f, 0f)) };
            CrimeInput high = Tower(60f) with { EducationTarget = CrimeMath.EducationTarget(Tower(60f).Elementary, Tower(60f).HighSchool, new SchoolLink(-1, 0f, 0f, 0f)) };

            Assert.DoesNotContain(CrimeOutlook.Evaluate(new[] { low }, Classes()).Zones[0].Steps, s => s.Action == CrimeAction.SchoolRoom);
            CrimeStep step = CrimeOutlook.Evaluate(new[] { high with { Education = 0f } }, Classes()).Zones[0].Steps.FirstOrDefault(s => s.Action == CrimeAction.SchoolRoom);
            if (step != null)
            {
                Assert.Equal(3, step.TargetLot);
                Assert.True(step.Cut >= CrimeOutlook.MinCut);
            }
        }

        [Fact]
        public void AnOverloadedPoliceStationNeedsRoomAndAStationWithoutBudgetNeedsMoney()
        {
            CrimeInput lot = Lot(1, 0f, education: 60f, target: 60f, policeQuality: 40f) with
            {
                PoliceUtilization = 40f, PoliceUsage = 1.6f, PoliceBudget = 100f, PoliceFunding = 100f,
            };
            CrimeInput poor = Lot(1, 0f, education: 60f, target: 60f, policeQuality: 40f) with
            {
                PoliceUtilization = 100f, PoliceBudget = 40f, PoliceFunding = 100f,
            };

            CrimeStep room = CrimeOutlook.Evaluate(new[] { lot }, Classes()).Zones[0].Steps.Single(s => s.Action == CrimeAction.PoliceRoom);
            CrimeStep budget = CrimeOutlook.Evaluate(new[] { poor }, Classes()).Zones[0].Steps.Single(s => s.Action == CrimeAction.PoliceBudget);

            Assert.Equal(9, room.TargetLot);
            Assert.Equal(160, room.Args[0]);
            Assert.Equal(40, budget.Args[0]);
            Assert.True(room.Cut > 0.05f && budget.Cut > 0.05f);
        }

        [Fact]
        public void NoPoliceStationIsAStepToBuildOne()
        {
            CrimeZone zone = CrimeOutlook.Evaluate(new[] { Lot(1, 0f, education: 60f, target: 60f, policeLot: -1) }, Classes()).Zones[0];

            Assert.Contains(zone.Steps, s => s.Action == CrimeAction.NewPolice);
        }

        [Fact]
        public void TheMiddleClassStepNeedsMostlyLowIncomeAndAResilienceThatIsHigher()
        {
            CrimeInput[] towers = { Lot(1, 0f, education: 60f, target: 60f) with { Estate = 0 }, Lot(2, 40f, education: 60f, target: 60f) with { Estate = 0 } };

            CrimeZone better = CrimeOutlook.Evaluate(towers, Classes(0.3f, 0.6f)).Zones[0];
            CrimeZone same = CrimeOutlook.Evaluate(towers, Classes(0.3f, 0.3f)).Zones[0];

            CrimeStep step = better.Steps.Single(s => s.Action == CrimeAction.MiddleClass);
            Assert.True(step.Cut > 0f);
            Assert.Equal(100, step.Args[0]);
            Assert.DoesNotContain(same.Steps, s => s.Action == CrimeAction.MiddleClass);
        }

        [Fact]
        public void AtMostThreeStepsAreKept()
        {
            CrimeInput lot = Lot(1, 0f, education: 5f, target: 60f, policeLot: -1) with { Estate = 0 };

            Assert.InRange(CrimeOutlook.Evaluate(new[] { lot }, Classes()).Zones[0].Steps.Count, 1, CrimeOutlook.MaxSteps);
        }

        [Fact]
        public void OneBigBuildingIsTheTopEmitter()
        {
            CrimeInput tower = Lot(1, 0f, occupants: 1500);
            CrimeInput small = Lot(2, 60f, occupants: 100, security: 50f);

            CrimeZone zone = CrimeOutlook.Evaluate(new[] { tower, small }, Classes()).Zones[0];

            Assert.Equal(1, zone.TopEmitters[0].Lot.LotIndex);
            Assert.True(zone.TopEmitters[0].Share >= CrimeOutlook.TopShare);
        }

        [Theory]
        [InlineData(60f, 97f, 100f, 100f, 57f)]
        [InlineData(60f, 100f, 100f, 100f, 60f)]
        [InlineData(60f, 100f, 80f, 100f, 48f)]
        [InlineData(60f, 100f, 100f, 50f, 30f)]
        [InlineData(10f, 50f, 100f, 100f, 0f)]
        public void SchoolQualityIsTheGamesFormula(float baseScore, float utilization, float budget, float funding, float expected)
        {
            Assert.Equal(expected, CrimeMath.SchoolQuality(baseScore, utilization, budget, funding), 3);
        }

        // ---------- 4. Cards ----------

        private static CitySnapshot Snapshot(params CrimeInput[] lots)
        {
            var city = new CityState { Population = 50000, Crime = lots, CrimeClasses = Classes() };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            return new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>());
        }

        [Fact]
        public void EachZoneGetsACardOfTheSecurityCategory()
        {
            CitySnapshot snapshot = Snapshot(Lot(1, 0f), Lot(2, 100f), Lot(3, 2000f, security: 30f));

            IReadOnlyList<Advice> cards = ServicesAdvisor.CrimeAdvice(snapshot);

            Assert.Equal(2, cards.Count);
            Assert.All(cards, c => Assert.Equal(Category.Security, c.Category));
            Assert.Equal("crime|1", cards[0].Id);
            Assert.Equal(Severity.Warning, cards[0].Severity);
            Assert.Equal(2, cards[0].Places.Count);
            Assert.Equal(Severity.Watch, cards[1].Severity);
            Assert.Equal(3, snapshot.Report.Categories.Single(c => c.Category == Category.Security).AtRisk);
        }

        [Fact]
        public void MoreThanThreeZonesShareTheLastCard()
        {
            CitySnapshot snapshot = Snapshot(Lot(1, 0f), Lot(2, 1000f), Lot(3, 2000f), Lot(4, 3000f), Lot(5, 4000f));

            IReadOnlyList<Advice> cards = ServicesAdvisor.CrimeAdvice(snapshot);

            Assert.Equal(3, cards.Count);
            Assert.Equal(CrimeKeys.TitleMany, cards[2].TitleKey);
            Assert.Equal(3, cards[2].Places.Count);
            Assert.Equal(3, cards[2].Args[5]);
        }

        [Fact]
        public void TheCardTextsAreWrittenAndHaveNoKeysLeft()
        {
            CitySnapshot snapshot = Snapshot(Lot(1, 0f));
            Advice card = ServicesAdvisor.CrimeAdvice(snapshot).Single();
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), s => s.ToString());

            foreach (string text in new[] { texts.Title(card), texts.Cause(card), texts.Fix(card), texts.Note(card) })
            {
                Assert.False(string.IsNullOrWhiteSpace(text));
                Assert.DoesNotContain("cityadvisor.", text);
                Assert.DoesNotContain("{", text);
            }
            Assert.Contains("1 unsafe building", texts.Title(card));
        }

        [Fact]
        public void TheGameSecurityCardIsLeftOutWhenACrimeCardExists()
        {
            int[] counts = new int[(int)GameAlert.Security + 1];
            counts[(int)GameAlert.Security] = 4;
            Advice crime = ServicesAdvisor.CrimeAdvice(Snapshot(Lot(1, 0f, security: 30f))).Single();

            Assert.DoesNotContain(ServicesAdvisor.GameAlertAdvice(counts, new[] { crime }), a => a.Category == Category.Security);
            Assert.Single(ServicesAdvisor.GameAlertAdvice(counts, new Advice[0]), a => a.Category == Category.Security);
        }
    }
}
