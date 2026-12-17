using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.2.1 in-game fixes: what each bus card button does, the local coverage group and the suggested stops.</summary>
    public class V121BusUiTests
    {
        private static RoadSnapshot Road(int index, float x, float z = 0f, bool highway = false, bool pedestrian = false) => new()
        {
            Index = index, Start = new MapPoint(x - 50f, 0f, z), Mid = new MapPoint(x, 0f, z), End = new MapPoint(x + 50f, 0f, z),
            LengthMeters = 100f, Flow = 1f, CarLanes = pedestrian ? 0 : 2, IsHighway = highway, IsPedestrian = pedestrian,
        };

        private static TransitLine Line(int id)
        {
            List<MapPoint> points = new();
            for (float x = 0f; x <= 2000f; x += 50f) points.Add(new MapPoint(x, 0f, 0f));
            return new TransitLine
            {
                Id = id, Number = 1, Points = points,
                Stops = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(2000f, 0f, 0f) },
                Stats = new TransitLineStats { LineId = id, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 2000f, Speed = 1f },
            };
        }

        private static List<LotPoint> Block(float x, float z, int count, int residents, int jobs = 0)
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < count; i++) lots.Add(new LotPoint(x + (i * 20f), z, residents, jobs));
            return lots;
        }

        private static TransitAdviceInput Input(IReadOnlyList<RoadSnapshot> roads, IReadOnlyList<LotPoint> lots) => new()
        {
            Roads = roads, Lines = new[] { Line(7) }, Lots = lots, CongestionPasses = 100,
        };

        // ---------- the buttons of the cards ----------

        [Fact]
        public void TheCoverageCardOffersHomesAndStopsWhenThereAreStops()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new[] { Road(1, 5050f) }, Block(5000f, 20f, 10, 100)));
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(CardMapAction.HomesAndStops, card.MapAction);
            Assert.NotEmpty(r.SuggestedStops);
            Assert.Equal(BusAdviceKeys.CoverageFix, card.FixKey);
        }

        [Fact]
        public void TheCoverageCardWithNoRoadKeepsTheHomesButtonAndTheShortFix()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new List<RoadSnapshot>(), Block(5000f, 20f, 10, 100)));
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(CardMapAction.Homes, card.MapAction);
            Assert.Equal(BusAdviceKeys.CoverageFixNoStops, card.FixKey);
        }

        [Fact]
        public void TheLineCardsShowTheLineAndTheJamCardShowsStreets()
        {
            TransitLine line = Line(7);
            TransitLineStats stats = new() { LineId = 7, Users = 1, Assigned = 6, Optimal = 2, Stops = 2, LengthMeters = 2000f, Speed = 1f };
            line = line with { Stats = stats };
            TransitAdviceInput input = new() { Roads = new[] { Road(1, 10f) with { Flow = 0.2f } }, Lines = new[] { line }, CongestionPasses = 100 };
            TransitAdviceResult first = TransitAdvisor.Evaluate(input);
            TransitAdviceResult r = TransitAdvisor.Evaluate(input with { State = first.State });
            Advice jam = r.Cards.Single(c => c.Id == TransitAdvisor.JamCardId);
            Assert.Equal(CardMapAction.Streets, jam.MapAction);
            Advice[] lineCards = r.Cards.Where(c => c.Id.StartsWith("transit|Bus|7|")).ToArray();
            Assert.NotEmpty(lineCards);
            foreach (Advice card in lineCards)
            {
                Assert.Equal(CardMapAction.Line, card.MapAction);
                Assert.Equal(7, card.LineId);
            }
        }

        [Fact]
        public void ALineCardWithNoPlaceOfItsOwnFlyToTheCentreOfTheLine()
        {
            Advice card = new() { Id = "x", MapAction = CardMapAction.Line, LineId = 7, Target = new MapTarget(10f, 0f, 20f) };
            Assert.Single(FocusPlaces.PlacesOf(card));
        }

        // ---------- the local group ----------

        [Fact]
        public void TheHereGroupStaysWithin1000MetresOfTheDensestPlace()
        {
            // A chain of homes, 380 m apart, all with no stop: one connected cluster 7 km long. "Here" is a part of it.
            List<LotPoint> lots = new();
            for (int i = 0; i < 20; i++) lots.Add(new LotPoint(5000f + (i * 380f), 5000f, 100, 5));
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new List<RoadSnapshot>(), lots));
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            int here = (int)card.Args[1];
            int all = (int)card.Args[4];
            Assert.Equal(2000, all);
            Assert.InRange(here, 100, 700);
            Assert.True(here < all);
            Assert.Equal(BusAdviceKeys.CoverageCauseTotal, card.CauseKey);
        }

        [Fact]
        public void WhenHereIsAllThereIsNoInTotalSentence()
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(Input(new List<RoadSnapshot>(), Block(5000f, 5000f, 5, 100)));
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(card.Args[1], card.Args[4]);
            Assert.Equal(BusAdviceKeys.CoverageCauseNoJobs, card.CauseKey);   // No job here: the sentence does not say "and 0 jobs"
        }

        // ---------- suggested stops ----------

        [Fact]
        public void StopsGoOnRoadsWithTheBestFirstAndNoPeopleCountedTwice()
        {
            List<LotPoint> lots = Block(1000f, 30f, 10, 50);                 // 500 residents around x 1000..1180
            lots.AddRange(Block(4000f, 30f, 10, 30));                         // 300 residents around x 4000..4180
            RoadSnapshot[] roads = { Road(1, 1090f), Road(2, 4090f) };
            IReadOnlyList<LotPoint> all = lots;
            IReadOnlyList<SuggestedStop> stops = StopSuggester.Suggest(all, Enumerable.Range(0, lots.Count).ToList(), roads, 400f);
            Assert.Equal(2, stops.Count);
            Assert.Equal(1, stops[0].RoadIndex);
            Assert.Equal(500, stops[0].Residents);
            Assert.Equal(2, stops[1].RoadIndex);
            Assert.Equal(300, stops[1].Residents);
        }

        [Fact]
        public void AStopNeverGoesOnAHighwayOrAPedestrianStreet()
        {
            List<LotPoint> lots = Block(1000f, 30f, 10, 50);
            RoadSnapshot[] roads =
            {
                Road(1, 1090f, highway: true), Road(2, 1090f, pedestrian: true), Road(3, 1300f),
            };
            IReadOnlyList<SuggestedStop> stops = StopSuggester.Suggest(lots, Enumerable.Range(0, lots.Count).ToList(), roads, 400f);
            Assert.NotEmpty(stops);
            Assert.All(stops, s => Assert.Equal(3, s.RoadIndex));
        }

        [Fact]
        public void TheSecondStopCoversOnlyWhatTheFirstLeft()
        {
            // Two roads cover the same homes: the second suggestion must not repeat them.
            List<LotPoint> lots = Block(1000f, 30f, 10, 50);
            RoadSnapshot[] roads = { Road(1, 1090f), Road(2, 1100f) };
            IReadOnlyList<SuggestedStop> stops = StopSuggester.Suggest(lots, Enumerable.Range(0, lots.Count).ToList(), roads, 400f);
            Assert.Single(stops);
            Assert.Equal(500, stops[0].Residents);
        }

        [Fact]
        public void AtMostFiveStopsAndNoneForAHandfulOfPeople()
        {
            List<LotPoint> lots = new();
            List<RoadSnapshot> roads = new();
            for (int i = 0; i < 8; i++)
            {
                lots.Add(new LotPoint(1000f + (i * 3000f), 0f, 200, 0));
                roads.Add(Road(i, 1000f + (i * 3000f)));
            }
            IReadOnlyList<SuggestedStop> stops = StopSuggester.Suggest(lots, Enumerable.Range(0, lots.Count).ToList(), roads, 400f);
            Assert.Equal(StopSuggester.MaxStops, stops.Count);

            List<LotPoint> few = new() { new LotPoint(0f, 0f, StopSuggester.MinResidents - 1, 0) };
            Assert.Empty(StopSuggester.Suggest(few, new[] { 0 }, new[] { Road(1, 0f) }, 400f));
        }

        [Fact]
        public void TheManhattanReachIsKept()
        {
            // A home 300 m east and 150 m north of the road point is 450 m away by Manhattan: out of reach.
            List<LotPoint> lots = new() { new LotPoint(300f, 150f, 500, 0) };
            Assert.Empty(StopSuggester.Suggest(lots, new[] { 0 }, new[] { Road(1, 0f) }, 400f));
        }
    }
}
