using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using Xunit;

namespace CityAdvisor.Tests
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
            Assert.Empty(ServiceKinds.Of(Category.Nature));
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
            var view = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.Elementary }, BuildingFilter.All);
            Assert.Equal(2, view.Buildings(Sample()).Count);
            Assert.All(view.Buildings(Sample()), b => Assert.Equal(ServiceKind.Elementary, b.Snapshot.Kind));
        }

        [Fact]
        public void SelectingAllSubTypesOrNoneMeansNoSubTypeFilter()
        {
            var all = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.Elementary, ServiceKind.HighSchool, ServiceKind.University }, BuildingFilter.All);
            var none = new ViewFilter(new[] { Category.Education }, new ServiceKind[0], BuildingFilter.All);
            Assert.False(all.HasKindFilter);
            Assert.False(none.HasKindFilter);
            Assert.Equal(4, all.Buildings(Sample()).Count);
        }

        [Fact]
        public void KindsOfOtherCategoriesAreIgnored()
        {
            // Police is a security kind: with the education category it must not filter anything.
            var view = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.Police }, BuildingFilter.All);
            Assert.False(view.HasKindFilter);
            Assert.Equal(4, view.Buildings(Sample()).Count);
        }

        [Fact]
        public void TwoOfThreeSubTypesKeepsTheSelectedOnes()
        {
            var view = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.HighSchool, ServiceKind.University }, BuildingFilter.All);
            Assert.Equal(2, view.Buildings(Sample()).Count);
        }

        [Fact]
        public void SeveralCategoriesShowTheBuildingsOfAllOfThem()
        {
            var view = new ViewFilter(new[] { Category.Security, Category.Health }, new[] { ServiceKind.Police }, BuildingFilter.All);

            Assert.False(view.HasKindFilter);   // Sub-types need exactly one category
            Assert.Equal(3, view.Buildings(Sample()).Count);
            Assert.DoesNotContain(view.Buildings(Sample()), b => b.Category is Category.Education or Category.Waste);
            Assert.True(view.PassesAdvice(new Advice { Category = Category.Health }));
            Assert.False(view.PassesAdvice(new Advice { Category = Category.Education }));
        }

        [Fact]
        public void CountsEqualListLengthForEveryCombination()
        {
            var reports = Sample();
            var advice = new List<Advice>
            {
                new Advice { Id = "a", Category = Category.Education, Service = CoverageService.Elementary },
                new Advice { Id = "b", Category = Category.Education, Service = CoverageService.HighSchool },
                new Advice { Id = "c", Category = Category.Health, Service = CoverageService.Hospital },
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
                        var view = new ViewFilter(c.HasValue ? new[] { c.Value } : null, kinds, status);
                        int buildings = view.Buildings(reports).Count;
                        Assert.Equal(buildings, view.Buildings(reports).Count);
                        Assert.Equal(view.Cards(advice).Count, advice.Count(v => view.PassesAdvice(v)));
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
        public void FarLotsAreNotAReasonToBuild()
        {
            var lots = new[] { Lot(1, 0, 0, 10, far: true), Lot(2, 100, 0, 10, far: true) };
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

        private static ServiceNumbers Numbers(float perWorker = 5f, float perBlock = 10f, float worker = 2f, float lot = 100f,
            float funding = 100f, float wage = 1f)
        {
            return new ServiceNumbers
            {
                CapacityPerWorker = perWorker, WorkersPerBlock = perBlock, CostPerWorker = worker, CostPerLot = lot,
                FundingPercent = funding, WageIndex = wage,
            };
        }

        [Theory]
        [InlineData(0f, 0)]
        [InlineData(1f, 1)]
        [InlineData(50f, 1)]
        [InlineData(50.1f, 2)]
        [InlineData(100f, 2)]
        public void BlocksAreRoundedUpWithoutGrowth(float needed, int blocks)
        {
            Assert.Equal(blocks, BuildingAdvisor.BlocksFor(needed, Numbers()));
        }

        [Fact]
        public void SizeHasNoGrowthFactor()
        {
            // 100 people, 50 per block: exactly 2 blocks and 20 workers.
            BuildingAdvice a = BuildingAdvisor.Plan(100f, 2, Numbers(), 1000f);
            Assert.Equal(100, a.People);
            Assert.Equal(20, a.Workers);
            Assert.Equal(2, a.Blocks);
            Assert.Equal(140f, a.MonthlyCost, 3);
            Assert.Equal(0.14f, a.ShareOfServiceSpend, 3);
        }

        [Fact]
        public void ASmallerBuildingPromisesOnlyItsOwnPlaces()
        {
            Assert.Equal(50, BuildingAdvisor.Plan(100f, 1, Numbers(), 0f).People);
        }

        [Fact]
        public void FundingAndWageIndexScaleTheCost()
        {
            // 20 workers x 1 x 50 % x wage 2 = 20
            Assert.Equal(20f, BuildingAdvisor.Plan(100f, 2, Numbers(worker: 1f, lot: 0f, funding: 50f, wage: 2f), 0f).MonthlyCost, 3);
        }

        [Fact]
        public void WithoutGameNumbersThereIsNoSize()
        {
            Assert.Equal(0, BuildingAdvisor.BlocksFor(100f, Numbers(perWorker: 0f)));
            Assert.Equal(0, BuildingAdvisor.BlocksFor(100f, Numbers(perBlock: 0f)));
        }
    }
}
