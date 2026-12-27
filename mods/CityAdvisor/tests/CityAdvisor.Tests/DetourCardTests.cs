using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.5.0 P5: the detour card of a slow line, through the advisor: its keys, its marks and the diagnostics record.</summary>
    public class DetourCardTests
    {
        /// <summary>The crossroads of <see cref="DetourTests"/>: a jammed short way (road 2) and a green way (road 4) between roads 1 and 3.</summary>
        private static LaneGraph Crossroads()
        {
            int[] start = new int[101];
            var edges = new List<(int From, int To, double Length)> { (20, 40, 500.0), (40, 60, 500.0), (20, 80, 700.0), (80, 60, 700.0) };
            foreach (var e in edges) { start[e.From + 1]++; }
            for (int i = 0; i < 100; i++) { start[i + 1] += start[i]; }
            int[] target = new int[edges.Count];
            double[] length = new double[edges.Count];
            int[] fill = (int[])start.Clone();
            foreach (var e in edges.OrderBy(e => e.From))
            {
                target[fill[e.From]] = e.To;
                length[fill[e.From]] = e.Length;
                fill[e.From]++;
            }
            double[] congestion = Enumerable.Repeat(1.0, 100).ToArray();
            congestion[40] = 0.2;
            return new LaneGraph(start, target, length, new byte[100], new byte[100], congestion, Enumerable.Repeat(-1, 5).ToArray(),
                Enumerable.Repeat(10.0, 5).ToArray(), 2.0, 6.0, 2.0);
        }

        private static RoadSnapshot Street(int index, float length) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = 1, Flow = 0.2f, Volume = 1f,
        };

        private static TransitLine SlowLineOnTheCrossroads() => new()
        {
            Id = 7, Number = 3, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(2000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 7, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 2000f, Speed = 0.2f },
            Route = new RouteNode[] { new(5, true), new(20, false), new(40, false), new(60, false), new(65, true) },
            StopRoads = new[] { 0, 3 },   // 2.3.0 §6.2: the stops are on streets 0 and 3, so the detour is between stop 1 and stop 2
        };

        private static readonly RoadSnapshot[] Roads = { Street(1, 100f), Street(2, 500f), Street(3, 100f), Street(4, 700f) };

        /// <summary>The detour card of the crossroads, for the tests of the guide.</summary>
        internal static Advice DetourCard() => TransitAdvisor.Evaluate(new TransitAdviceInput
        {
            Roads = Roads, Lines = new[] { SlowLineOnTheCrossroads() }, Lanes = Crossroads(), CongestionPasses = 20,
        }).Cards.Single(c => c.TitleKey == BusAdviceKeys.DetourTitle);

        [Fact]
        public void TheDetourCardWaitsWithTheSlowCardUntilTheLineIsSlowForLong()
        {
            TransitAdviceResult At(double seconds, float speed, TransitAdviceState state) => TransitAdvisor.Evaluate(new TransitAdviceInput
            {
                Roads = Roads, Lanes = Crossroads(), CongestionPasses = 20, GameSeconds = seconds, State = state,
                Lines = new[] { SlowLineOnTheCrossroads() with { Stats = SlowLineOnTheCrossroads().Stats with { Speed = speed } } },
            });
            bool Shown(TransitAdviceResult r) => r.Cards.Any(c => c.TitleKey == BusAdviceKeys.DetourTitle);

            TransitAdviceResult slow = At(10, 0.2f, At(0, 0.9f, null).State);
            Assert.False(Shown(slow));
            Assert.False(Shown(At(189, 0.2f, slow.State)));
            Assert.True(Shown(At(190, 0.2f, slow.State)));
        }

        [Fact]
        public void ASlowLineGetsTheDetourCardWithItsKeysAndMarks()
        {
            var input = new TransitAdviceInput { Roads = Roads, Lines = new[] { SlowLineOnTheCrossroads() }, Lanes = Crossroads(), CongestionPasses = 20 };

            TransitAdviceResult r = TransitAdvisor.Evaluate(input);

            Advice card = r.Cards.Single(c => c.TitleKey == BusAdviceKeys.DetourTitle);
            Assert.Equal(BusAdviceKeys.DetourFix, card.FixKey);     // A card must have its fix text (the panel needs it)
            Assert.Equal(BusAdviceKeys.DetourNote, card.NoteKey);
            Assert.Equal(BusAdviceKeys.DetourCause, card.CauseKey);
            Assert.Equal(CardMapAction.Detour, card.MapAction);
            Assert.NotNull(card.Guide);   // 2.3.0 §4.1: the detour's guide ends on the new street (road 4 in this fixture)
            Assert.Equal(GuideKind.Detour, card.Guide.Kind);
            Assert.Equal(4, card.Guide.TargetRoad);
            Assert.Equal(Category.Transport, card.Category);

            List<CongestedRoad> marks = r.LossRoads[card.Id].ToList();
            Assert.Contains(marks, m => m.RoadIndex == 2 && m.Severity == Severity.Warning);   // the jammed part in red
            Assert.Contains(marks, m => m.RoadIndex == 4 && m.Severity == Severity.Ok);        // the new way in green

            LineDetour d = Assert.Single(r.Detours);
            Assert.Equal(3, d.LineNumber);
            Assert.Equal(4, d.Suggestion.NewRoad);
            Assert.Equal(160.0, d.Suggestion.SavedSeconds, 6);
        }

        [Fact]
        public void TheDetourCardShowsTheRealStopNumbers()
        {
            var input = new TransitAdviceInput { Roads = Roads, Lines = new[] { SlowLineOnTheCrossroads() }, Lanes = Crossroads(), CongestionPasses = 20 };

            Advice card = Assert.Single(TransitAdvisor.Evaluate(input).Cards, c => c.TitleKey == BusAdviceKeys.DetourTitle);
            Assert.Equal(1, card.Args[1]);   // from stop 1
            Assert.Equal(2, card.Args[2]);   // to stop 2
            Assert.Equal("Transport", card.Args[6]);
            Assert.Equal("Manage Transit Lines", card.Args[7]);
        }

        [Fact]
        public void TheDetourCardWithoutAClearPairHasTheTitleWithoutNumbers()
        {
            TransitLine line = SlowLineOnTheCrossroads() with { StopRoads = new[] { 0, 0 } };   // two stops on street 0: no clear pair
            var input = new TransitAdviceInput { Roads = Roads, Lines = new[] { line }, Lanes = Crossroads(), CongestionPasses = 20 };

            Advice card = Assert.Single(TransitAdvisor.Evaluate(input).Cards, c => c.TitleKey == BusAdviceKeys.DetourTitleNoStops);
            Assert.Equal(0, card.Args[1]);
            Assert.Equal(0, card.Args[2]);
        }

        [Fact]
        public void NoLaneGraphNoDetourCard()
        {
            var input = new TransitAdviceInput { Roads = Roads, Lines = new[] { SlowLineOnTheCrossroads() }, CongestionPasses = 20 };

            TransitAdviceResult r = TransitAdvisor.Evaluate(input);

            Assert.DoesNotContain(r.Cards, c => c.TitleKey == BusAdviceKeys.DetourTitle);
            Assert.Empty(r.Detours);
        }
    }
}
