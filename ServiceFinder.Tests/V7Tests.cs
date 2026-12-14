using System.Collections.Generic;
using System.Linq;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using Xunit;

namespace ServiceFinder.Tests
{
    /// <summary>Tests of the v7 pure logic: Loc parser, sub-types, the one filter, site planning and sizing.</summary>
    public class V7Tests
    {
        // ---------- LocJson ----------

        [Fact]
        public void LocJsonReadsEveryEntry()
        {
            var map = LocJson.Parse("{\"entries\":[{\"key\":\"a.b\",\"text\":\"Hola\"},{\"key\":\"c\",\"text\":\"Mundo\"}]}");
            Assert.Equal(2, map.Count);
            Assert.Equal("Hola", map["a.b"]);
            Assert.Equal("Mundo", map["c"]);
        }

        [Fact]
        public void LocJsonIgnoresOtherPropertiesAndBom()
        {
            var map = LocJson.Parse("﻿{\"version\":2,\"entries\":[{\"note\":null,\"key\":\"k\",\"text\":\"t\",\"n\":[1,2.5,true]}]}");
            Assert.Single(map);
            Assert.Equal("t", map["k"]);
        }

        [Fact]
        public void LocJsonDecodesEscapes()
        {
            var map = LocJson.Parse("{\"entries\":[{\"key\":\"q\",\"text\":\"Di \\\"sí\\\"\\n\\u00e9\\\\\"}]}");
            Assert.Equal("Di \"sí\"\né\\", map["q"]);
        }

        [Fact]
        public void LocJsonEmptyListIsEmpty()
        {
            Assert.Empty(LocJson.Parse("{\"entries\":[]}"));
        }

        [Fact]
        public void LocJsonDamagedFileThrows()
        {
            Assert.Throws<System.FormatException>(() => LocJson.Parse("{\"entries\":[{\"key\":\"a\""));
            Assert.Throws<System.FormatException>(() => LocJson.Parse("{\"other\":1}"));
            Assert.Throws<System.FormatException>(() => LocJson.Parse("{\"entries\":[]} trailing"));
        }

        [Fact]
        public void LocJsonReadsTheShippedEnglishFile()
        {
            var map = LocJson.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(LocFiles.Folder(), "English.json")));
            Assert.True(map.Count > 100);
        }

        // ---------- Sub-types ----------

        [Fact]
        public void ChipsPerCategoryMatchTheGame()
        {
            Assert.Equal(3, ServiceKinds.Of(Category.Education).Count);
            Assert.Equal(3, ServiceKinds.Of(Category.Security).Count);
            Assert.Equal(2, ServiceKinds.Of(Category.Waste).Count);
            Assert.Empty(ServiceKinds.Of(Category.Health));
            Assert.Empty(ServiceKinds.Of(Category.Parks));
            Assert.Empty(ServiceKinds.Of(Category.Transport));
            Assert.Empty(ServiceKinds.Of(Category.Energy));
        }

        [Fact]
        public void EveryKindBelongsToItsOwnCategory()
        {
            foreach (Category c in System.Enum.GetValues(typeof(Category)))
            {
                foreach (ServiceKind k in ServiceKinds.Of(c))
                {
                    Assert.Equal(c, ServiceKinds.CategoryOf(k));
                }
            }
        }

        [Fact]
        public void CoverageServicesMapToTheirKind()
        {
            Assert.Equal(ServiceKind.Elementary, ServiceKinds.KindOf(CoverageService.Elementary));
            Assert.Equal(ServiceKind.Fire, ServiceKinds.KindOf(CoverageService.Fire));
            Assert.Equal(ServiceKind.None, ServiceKinds.KindOf(CoverageService.Hospital));
            Assert.Equal(ServiceKind.None, ServiceKinds.KindOf(null));
        }

        // ---------- ViewFilter ----------

        private static BuildingReport Report(Category category, ServiceKind kind, float usage = 0.5f)
        {
            BuildingSnapshot snap = TestData.Open(category);
            snap = new BuildingSnapshot
            {
                LotIndex = 0, Category = category, IsBuilt = true, IsOpen = true, Kind = kind,
                Users = 50f, Capacity = 100f, Workers = 10f, Jobs = 10f, FundingPercent = 100f, Floors = 1, MaxFloors = 3,
            };
            return new BuildingReport(snap, 0, Diagnosis.Ok, usage);
        }

        private static List<BuildingReport> Sample()
        {
            return new List<BuildingReport>
            {
                Report(Category.Education, ServiceKind.Elementary),
                Report(Category.Education, ServiceKind.Elementary),
                Report(Category.Education, ServiceKind.HighSchool),
                Report(Category.Education, ServiceKind.University),
                Report(Category.Security, ServiceKind.Police),
                Report(Category.Security, ServiceKind.Fire),
                Report(Category.Waste, ServiceKind.Landfill),
                Report(Category.Health, ServiceKind.None),
            };
        }

        [Fact]
        public void AllFilterKeepsEverything()
        {
            var view = new ViewFilter(null, new ServiceKind[0], BuildingFilter.All);
            Assert.Equal(8, view.Buildings(Sample()).Count);
        }

        [Fact]
        public void KindsApplyOnlyInsideTheirCategory()
        {
            var view = new ViewFilter(Category.Education, new[] { ServiceKind.Elementary }, BuildingFilter.All);
            Assert.Equal(2, view.Buildings(Sample()).Count);
            Assert.All(view.Buildings(Sample()), b => Assert.Equal(ServiceKind.Elementary, b.Snapshot.Kind));
        }

        [Fact]
        public void SelectingAllSubTypesOrNoneMeansNoSubTypeFilter()
        {
            var all = new ViewFilter(Category.Education, new[] { ServiceKind.Elementary, ServiceKind.HighSchool, ServiceKind.University }, BuildingFilter.All);
            var none = new ViewFilter(Category.Education, new ServiceKind[0], BuildingFilter.All);
            Assert.False(all.HasKindFilter);
            Assert.False(none.HasKindFilter);
            Assert.Equal(4, all.Buildings(Sample()).Count);
        }

        [Fact]
        public void KindsOfOtherCategoriesAreIgnored()
        {
            // Police is a security kind: with the education category it must not filter anything.
            var view = new ViewFilter(Category.Education, new[] { ServiceKind.Police }, BuildingFilter.All);
            Assert.False(view.HasKindFilter);
            Assert.Equal(4, view.Buildings(Sample()).Count);
        }

        [Fact]
        public void TwoOfThreeSubTypesKeepsTheSelectedOnes()
        {
            var view = new ViewFilter(Category.Education, new[] { ServiceKind.HighSchool, ServiceKind.University }, BuildingFilter.All);
            Assert.Equal(2, view.Buildings(Sample()).Count);
        }

        [Fact]
        public void CountsEqualListLengthForEveryCombination()
        {
            var reports = Sample();
            var coverage = new List<ServiceCoverage>
            {
                new ServiceCoverage(CoverageService.Elementary, CoverageGap.Uncovered, true, new List<LotNeedSnapshot>()),
                new ServiceCoverage(CoverageService.HighSchool, CoverageGap.Far, false, new List<LotNeedSnapshot>()),
                new ServiceCoverage(CoverageService.Hospital, CoverageGap.Far, true, new List<LotNeedSnapshot>()),
            };
            var problems = new List<ProblemGroup>
            {
                new ProblemGroup(Category.Education, ProblemId.NoWorkers, Severity.Critical, new[] { reports[0], reports[2] }, 0f, 0f, 0f),
            };
            Category?[] categories = { null, Category.Education, Category.Security, Category.Waste, Category.Health };
            foreach (Category? c in categories)
            {
                IReadOnlyList<ServiceKind> offered = c.HasValue ? ServiceKinds.Of(c.Value) : new ServiceKind[0];
                var subsets = new List<IEnumerable<ServiceKind>> { new ServiceKind[0] };
                foreach (ServiceKind k in offered)
                {
                    subsets.Add(new[] { k });
                }
                foreach (BuildingFilter status in new[] { BuildingFilter.All, BuildingFilter.Problems, BuildingFilter.Full, BuildingFilter.Closed })
                {
                    foreach (IEnumerable<ServiceKind> kinds in subsets)
                    {
                        var view = new ViewFilter(c, kinds, status);
                        int buildings = view.Buildings(reports).Count;
                        Assert.Equal(buildings, view.Buildings(reports).Count);
                        Assert.Equal(view.Coverage(coverage).Count, coverage.Count(v => view.PassesCoverage(v)));
                        Assert.Equal(view.Problems(problems).Count, problems.Count(v => view.PassesGroup(v)));
                    }
                }
            }
        }

        // ---------- SitePlanner ----------

        private static LotNeedSnapshot Lot(int index, float x, float z, float users, bool far = false)
        {
            // Uncovered (no assigned building) unless far is set, then 500 m away.
            var need = far
                ? new ServiceNeed(CoverageService.Elementary, users, 99, 500f)
                : new ServiceNeed(CoverageService.Elementary, users, -1, -1f);
            return new LotNeedSnapshot(index, true, x, 0f, z, new[] { need });
        }

        [Fact]
        public void SingleClusterIsCoveredByOneSite()
        {
            var lots = new[] { Lot(1, 0, 0, 10), Lot(2, 100, 0, 10), Lot(3, 0, 100, 10) };
            Assert.True(SitePlanner.TryPlan(lots, CoverageService.Elementary, new List<(float, float, float)>(), out SitePlan plan));
            Assert.Equal(3, plan.CoveredLots);
            Assert.Equal(30f, plan.CoveredDemand);
            Assert.Equal(3, plan.TotalGapLots);
        }

        [Fact]
        public void TwoClustersPickTheBiggerOneNotTheMiddle()
        {
            // Small cluster near (0,0); big cluster of 5 lots near (2000, 0). The centroid would sit between them.
            var lots = new List<LotNeedSnapshot>
            {
                Lot(1, 0, 0, 10), Lot(2, 50, 0, 10),
                Lot(3, 2000, 0, 10), Lot(4, 2050, 0, 10), Lot(5, 2000, 50, 10), Lot(6, 2050, 50, 10), Lot(7, 2025, 25, 10),
            };
            Assert.True(SitePlanner.TryPlan(lots, CoverageService.Elementary, new List<(float, float, float)>(), out SitePlan plan));
            Assert.True(plan.X > 1900f, "site must be in the big cluster, was x=" + plan.X);
            Assert.Equal(5, plan.CoveredLots);
        }

        [Fact]
        public void SiteNearAnExistingBuildingIsRejected()
        {
            var lots = new[] { Lot(1, 0, 0, 10), Lot(2, 50, 0, 10) };
            var existing = new List<(float, float, float)> { (10f, 0f, 10f) };
            // Every candidate is within 150 m of the existing building: no admissible site.
            Assert.False(SitePlanner.TryPlan(lots, CoverageService.Elementary, existing, out _));
        }

        [Fact]
        public void FarAwayExistingBuildingIsNotAProblem()
        {
            var lots = new[] { Lot(1, 0, 0, 10), Lot(2, 50, 0, 10) };
            var existing = new List<(float, float, float)> { (5000f, 0f, 5000f) };
            Assert.True(SitePlanner.TryPlan(lots, CoverageService.Elementary, existing, out SitePlan plan));
            Assert.True(plan.AvgDistanceAfter <= plan.AvgDistanceBefore);
        }

        [Fact]
        public void NoGapMeansNoPlan()
        {
            var lots = new[] { new LotNeedSnapshot(1, true, 0, 0, 0, new[] { new ServiceNeed(CoverageService.Elementary, 10, 5, 100f) }) };
            Assert.False(SitePlanner.TryPlan(lots, CoverageService.Elementary, new List<(float, float, float)>(), out _));
        }

        [Fact]
        public void PlanIsDeterministic()
        {
            var lots = new[] { Lot(1, 0, 0, 10), Lot(2, 300, 0, 10), Lot(3, 600, 0, 10) };
            SitePlanner.TryPlan(lots, CoverageService.Elementary, new List<(float, float, float)>(), out SitePlan a);
            SitePlanner.TryPlan(lots, CoverageService.Elementary, new List<(float, float, float)>(), out SitePlan b);
            Assert.Equal(a.X, b.X);
            Assert.Equal(a.Z, b.Z);
        }

        // ---------- BuildingAdvisor ----------

        [Fact]
        public void RisingTrendSizesWithGrowthAndBlocks()
        {
            // 100 people x 1.25 = 125; 5 per worker = 25 workers; 10 per block = 3 blocks; floors 10: one building.
            BuildingAdvice a = BuildingAdvisor.Plan(100f, true, 5f, 10, 10, 2f, 100f, 100f, 1f, 1000f);
            Assert.Equal(125, a.NeededPeople);
            Assert.Equal(25, a.Workers);
            Assert.Equal(3, a.Blocks);
            Assert.Equal(1, a.Buildings);
            Assert.Equal(1.25f, a.Growth);
            Assert.Equal((25 * 2f + 100f), a.MonthlyCost, 3);
            Assert.Equal(0.15f, a.ShareOfServiceSpend, 3);
        }

        [Fact]
        public void FlatTrendUsesSmallerGrowth()
        {
            BuildingAdvice a = BuildingAdvisor.Plan(100f, false, 5f, 10, 10, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(110, a.NeededPeople);
            Assert.Equal(1.10f, a.Growth);
            Assert.Equal(0f, a.ShareOfServiceSpend);
        }

        [Fact]
        public void TooManyBlocksSplitIntoMoreBuildings()
        {
            // 1250 workers at 40 per block = 32 blocks; 10 floors per lot: 4 buildings of 8 blocks each.
            BuildingAdvice a = BuildingAdvisor.Plan(1000f, true, 1f, 40, 10, 0f, 0f, 100f, 1f, 0f);
            Assert.Equal(1250, a.NeededPeople);
            Assert.Equal(1250, a.Workers);
            Assert.Equal(32, a.Blocks);
            Assert.Equal(4, a.Buildings);
            Assert.Equal(8, a.BlocksPerBuilding);
            Assert.Equal(313, a.NeededPeoplePerBuilding);
        }

        [Fact]
        public void FundingAndWageIndexScaleTheCost()
        {
            BuildingAdvice a = BuildingAdvisor.Plan(100f, true, 5f, 10, 10, 1f, 0f, 50f, 2f, 0f);
            // workers 25 x 1 x 50% x wage 2 = 25
            Assert.Equal(25f, a.MonthlyCost, 3);
        }

        [Fact]
        public void ZeroCapacityDoesNotDivideByZero()
        {
            BuildingAdvice a = BuildingAdvisor.Plan(100f, true, 0f, 0, 0, 1f, 1f, 100f, 0f, 0f);
            Assert.Equal(0, a.Workers);
            Assert.Equal(0, a.Blocks);
            Assert.Equal(1, a.Buildings);
        }
    }
}

namespace ServiceFinder.Tests
{
    public class PlanTextsTests
    {
        [Fact]
        public void ProposalLinesCarryTheNumbers()
        {
            var values = new System.Collections.Generic.Dictionary<string, string>
            {
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanTitle] = "Proposal: {0} at the pin",
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanWhy] = "Why {0} of {1} {2} {3} %",
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanDistance] = "From {0} to {1}",
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanBuild] = "Build {0} {1} {2}",
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanSplit] = "Split {0} {1} {2}",
                [ServiceFinder.src.Core.Localization.CoverageKeys.PlanCost] = "Cost {0} {1}",
            };
            var text = new ServiceFinder.src.Core.Localization.TextFormatter(new TestData.DictionarySource(values));
            var planTexts = new ServiceFinder.src.Core.Localization.PlanTexts(text, s => "School");
            var site = new SitePlan(0, 0, 0, 3, 30f, 4, 40f, 250.4f, 120.6f);
            var advice = BuildingAdvisor.Plan(30f, true, 5f, 10, 10, 2f, 100f, 100f, 1f, 1000f);
            var lines = planTexts.Lines(CoverageService.Elementary, site, advice, "$5");
            Assert.Equal(5, lines.Count);
            Assert.Equal("Proposal: School at the pin", lines[0]);
            Assert.Equal("Why 3 of 4 School 75 %", lines[1]);
            Assert.Equal("From 250 to 121", lines[2]);
            Assert.Equal("Build 38 8 1", lines[3]);
            Assert.Equal("Cost $5 12", lines[4]);
        }
    }
}
