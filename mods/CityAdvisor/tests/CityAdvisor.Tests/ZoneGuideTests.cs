using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Zoning;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 part 4B (design 4.9.8): from the lots of the scan to the cards, the fingerprint and the checks of the list.</summary>
    [Collection("Perf")]   // 2.3.0: ABigCityIsFast measures time, so it does not share the processor with the other tests (337 ms with them, under 150 alone)
    public class ZoneGuideTests
    {
        private static RoadSnapshot Road(int index, float x, float z = 0f) => new()
        {
            Index = index, Start = new MapPoint(x - 5, 1f, z), Mid = new MapPoint(x, 1f, z), End = new MapPoint(x + 5, 1f, z),
        };

        private static HomeWealthInput Home(float x, int workers, int employed) => new() { X = x, Workers = workers, Employed = employed };

        private static ZoneLot Lot(float x, bool fits = true) => new() { At = new ZonePoint(x, 0), Fits = fits };

        private static CityState City(int empty = 0, ZoneCause cause = ZoneCause.Turn, ContractState contract = null, IReadOnlyList<HomeWealthInput> homes = null,
            bool zone = true, bool fits = true, float demand = 60f)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.Unemployed] = 36;
            return new CityState
            {
                Population = 50000,
                GameAlerts = counts,
                AlertSpots = new List<AlertSpot> { new(GameAlert.Unemployed, 3, 900f, 0f, 900f) { Kind = PlaceKind.Home } },
                Jobs = new JobsSnapshot
                {
                    Workforce = 20000, Jobless = 3000, Rate = 15f, ShownRate = 15f, FreeBusinessJobs = 100, LC = 40000, MC = 10000,
                    Sectors = new List<SectorJobs> { new(0, 5f, 9f, 100), new(1, demand, 9f, 100) },
                },
                WealthHomes = homes ?? new[] { Home(20f, 50, 10), Home(30f, 20, 20), Home(1020f, 100, 10) },
                Contract = contract ?? ContractState.Ok,
                Zone = !zone ? null : new ZoneFacts
                {
                    Sector = 1,
                    Lots = new[] { Lot(0, fits), Lot(10, fits), Lot(20, fits), Lot(1000, fits), Lot(1010, fits), Lot(1020, fits) },
                    EmptyLots = empty,
                    Causes = Enumerable.Repeat(cause, empty).ToList(),
                },
            };
        }

        private static readonly RoadSnapshot[] Roads = { Road(1, 0f), Road(2, 1000f), Road(3, 5000f) };

        private static Advice Card(CityState city, string id = "alert|jobs")
        {
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            var snapshot = new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>(), ZoneGuide.Of(city, Roads));
            return new AlertAdvisor().Evaluate(snapshot).Single(a => a.Id == id);
        }

        private static AdviceTexts Texts(string file = "English.json")
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
            return new AdviceTexts(f, new ProblemTexts(f), _ => "x");
        }

        [Fact]
        public void TheStreetsWithMorePeopleWithoutWorkComeFirst()
        {
            ZoneGuide guide = ZoneGuide.Of(City(), Roads);

            Assert.Equal(new[] { 1000f, 0f }, guide.Places.Select(p => p.X).ToArray());
            Assert.Equal(new[] { 2, 1 }, guide.Roads.Select(r => r.RoadIndex).ToArray());
            Assert.All(guide.Roads, r => Assert.Equal(Severity.Ok, r.Severity));   // Green on the map: not a jam
            Assert.Equal(130, guide.People);   // 40 + 0 + 90
        }

        [Fact]
        public void AHomeNearTwoStreetsCountsOnce()
        {
            ZoneGuide guide = ZoneGuide.Of(City(homes: new[] { Home(20f, 50, 10) }), new[] { Road(1, 0f), Road(4, 30f) });

            Assert.Equal(2, guide.Places.Count);
            Assert.Equal(40, guide.People);
        }

        [Fact]
        public void TheCardGetsTheButtonTheStreetsAndTheLine()
        {
            Advice card = Card(City());

            Assert.Equal(CardMapAction.ZoneStreets, card.MapAction);
            Assert.Equal(2, card.Places.Count);
            Assert.Equal(card.Places[0], card.Target);
            Assert.All(card.PlaceKinds, k => Assert.Equal(PlaceKind.Street, k));
            string fix = Texts().Fix(card);
            Assert.DoesNotContain("marked homes", fix);   // The map marks streets now
            Assert.EndsWith("The marked streets have land that fits basic offices, and 130 people without a job near. Look for free land beside them.", fix);
        }

        [Fact]
        public void TheGrowthCardGetsItToo()
        {
            CityState city = City();
            ((int[])city.GameAlerts)[(int)GameAlert.Unemployed] = 0;

            Assert.Equal(CardMapAction.ZoneStreets, Card(city, "jobs|growth").MapAction);
        }

        [Fact]
        public void EmptyLotsThatWaitForTheirTurnComeFirstAndTheZoneStays()
        {
            string fix = Texts().Fix(Card(City(empty: 4)));

            Assert.StartsWith("You already have 4 empty lots for basic offices. Fill them first.\nZone about", fix);
            Assert.Equal(CardMapAction.ZoneStreets, Card(City(empty: 4)).MapAction);
        }

        [Fact]
        public void EmptyLotsWithAnotherCauseReplaceTheZone()
        {
            Advice card = Card(City(empty: 4, cause: ZoneCause.Utilities));

            Assert.Equal("You already have 4 empty lots for basic offices. Most of them wait for this: power or water in the city.", Texts().Fix(card));
            Assert.NotEqual(CardMapAction.ZoneStreets, card.MapAction);
            Assert.Single(card.Places);   // Its homes stay on the map
        }

        [Fact]
        public void OneForgottenLotDoesNotHideTheZone()
        {
            Advice card = Card(City(empty: 1, cause: ZoneCause.Access));

            Assert.Contains("Zone about", Texts().Fix(card));
            Assert.Equal(CardMapAction.ZoneStreets, card.MapAction);
        }

        [Fact]
        public void WithoutStreetsThereIsNoButton()
        {
            Advice card = Card(City(fits: false));

            Assert.Equal(CardMapAction.Homes, card.MapAction);
            Assert.Equal(AlertKeys.JobsFixZone, card.FixKey);
            Assert.Null(ZoneGuide.Of(City(fits: false), Roads).FocusCard());
        }

        [Fact]
        public void ACardThatDoesNotAskForAZoneDoesNotChange()
        {
            Advice card = Card(City(demand: 2f, empty: 4));   // Less than 10 jobs asked for: the tax fix

            Assert.NotEqual(CardMapAction.ZoneStreets, card.MapAction);
            Assert.Null(card.FixFirst);
        }

        [Fact]
        public void NoGuideWithoutFactsOrWithTheListOff()
        {
            Assert.Null(ZoneGuide.Of(City(zone: false), Roads));
            Assert.Null(ZoneGuide.Of(City(contract: ContractState.Ok with { LotCheck = false }), Roads));
        }

        [Fact]
        public void TheGoalPlanUsesTheSameStreets()
        {
            ZoneGuide guide = ZoneGuide.Of(City(empty: 4), Roads);

            Assert.Equal(ZoneGuide.CardId, guide.FocusCard().Id);
            Assert.Equal(guide.Places, guide.FocusCard().Places);
            Assert.Equal(2, guide.Lines.Count);
        }

        [Fact]
        public void ALotWithEveryLineMetWaitsForItsTurn()
        {
            var ready = new ClassFacts { Estate = "BO", DemandOk = true, LandOk = true, FitPer100 = 100 };
            LotCheckResult list = LotCheck.ForEmptyLot(new EmptyLotFacts { Classes = new[] { ready } });

            Assert.True(list.ReadyToBuild);
            Assert.Equal(ZoneCause.Turn, ZoneAdvice.CauseOf(list));
        }

        [Fact]
        public void MostOfThemIsMoreThanHalf()
        {
            Assert.Equal(ZoneCause.Demand, ZoneAdvice.MainCause(new[] { ZoneCause.Demand, ZoneCause.Demand, ZoneCause.Turn }));
            Assert.Equal(ZoneCause.None, ZoneAdvice.MainCause(new[] { ZoneCause.Demand, ZoneCause.Turn }));
            Assert.Equal(ZoneCause.None, ZoneAdvice.MainCause(new ZoneCause[0]));
        }

        [Fact]
        public void TheFingerprintFollowsWhatChoosesTheStreets()
        {
            ulong Of(CityState city, IReadOnlyList<RoadSnapshot> roads) =>
                ScanFingerprint.Of(new AnalysisInput { City = city, BusAdvice = new TransitAdviceInput { Roads = roads } });

            ulong first = Of(City(), Roads);
            Assert.Equal(first, Of(City(), Roads));
            Assert.NotEqual(first, Of(City(empty: 1), Roads));
            Assert.NotEqual(first, Of(City(fits: false), Roads));
            Assert.NotEqual(first, Of(City(homes: new[] { Home(20f, 50, 11), Home(30f, 20, 20), Home(1020f, 100, 10) }), Roads));
            Assert.NotEqual(first, Of(City(), Roads.Take(2).ToArray()));
        }

        [Fact]
        public void TheRefreshOfAnUnchangedCityKeepsTheGuide()
        {
            var input = new AnalysisInput { City = City(), Services = new Dictionary<CoverageService, ServiceNumbers>(), BusAdvice = new TransitAdviceInput { Roads = Roads } };
            AnalysisOutput run = AnalysisPipeline.Run(input);

            Assert.True(run.Exception == null, run.Exception?.ToString());
            Assert.NotNull(run.Zone);
            Assert.Same(run.Zone, AnalysisPipeline.Refresh(input, run).Zone);
        }

        /// <summary>A building that only grows does not change class: it says nothing about "class not allowed" (4.9.6).</summary>
        [Fact]
        public void ABuildingThatOnlyGrowsIsNotAContradiction()
        {
            LotCheckResult list = LotCheck.ForUpgrade(new UpgradeFacts { HasHigherClass = true, NextEstate = "MC", MonthsSinceWork = 5, WealthOk = true });

            Assert.Null(LotCheckGuard.WorkAgrees(list, "LC", movedUp: false));
            Assert.False(LotCheckGuard.WorkAgrees(list, "MC", movedUp: true));
        }

        /// <summary>A city of about 60 000 residents: 15 000 lots and 4 000 streets, on the analysis thread.</summary>
        [Fact]
        public void ABigCityIsFast()
        {
            const int side = 125;
            var lots = new ZoneLot[15000];
            var homes = new HomeWealthInput[10000];
            for (int i = 0; i < lots.Length; i++)
            {
                lots[i] = new ZoneLot { At = new ZonePoint(i % side * 30, i / side * 30), Fits = i % 3 != 0 };
            }
            for (int i = 0; i < homes.Length; i++)
            {
                homes[i] = new HomeWealthInput { X = i % side * 30, Z = i / side * 30, Workers = 4, Employed = i % 5 == 0 ? 3 : 4 };
            }
            RoadSnapshot[] roads = Enumerable.Range(0, 4000).Select(i => Road(i, i % 63 * 60f, i / 63 * 60f)).ToArray();
            var city = new CityState { WealthHomes = homes, Zone = new ZoneFacts { Sector = 1, Lots = lots } };
            _ = ZoneGuide.Of(city, roads);   // Warm-up

            double best = double.MaxValue;
            for (int run = 0; run < 3; run++)
            {
                Stopwatch clock = Stopwatch.StartNew();
                Assert.Equal(ZonePlaces.MaxStreets, ZoneGuide.Of(city, roads).Places.Count);
                best = System.Math.Min(best, clock.Elapsed.TotalMilliseconds);
            }
            Assert.True(best < 150, $"{best:0} ms");
        }
    }
}
