using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Pipeline;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using Lines = System.Collections.Generic.IList<System.Collections.Generic.IDictionary<string, object>>;

namespace CityAdvisor.Tests
{
    /// <summary>The ferry lines of another mod: the read of "citystate.transit.v1", the cards and the words.</summary>
    public class FerryTests
    {
        private sealed class English : ITextSource
        {
            private readonly Dictionary<string, string> texts = LocFiles.Load("English.json");
            public bool TryGet(string key, out string text) => texts.TryGetValue(key, out text);
        }

        private static IDictionary<string, object> Stop(int id, float x, float z, params (string, object)[] more) =>
            With(new Dictionary<string, object> { ["id"] = id, ["x"] = x, ["y"] = 1f, ["z"] = z }, more);

        private static IDictionary<string, object> Line(int id, params (string, object)[] more) => With(new Dictionary<string, object>
        {
            ["id"] = id, ["mode"] = "ferry", ["number"] = id, ["state"] = "running",
            ["route"] = new[] { 0f, 1f, 0f, 50f, 1f, 80f, 100f, 1f, 0f },
            ["stops"] = new List<IDictionary<string, object>> { Stop(1, 0f, 0f), Stop(2, 100f, 0f) },
        }, more);

        /// <summary>Sets the values. A null takes the key out.</summary>
        private static IDictionary<string, object> With(Dictionary<string, object> d, (string Key, object Value)[] more)
        {
            foreach ((string key, object value) in more)
            {
                if (value == null) { d.Remove(key); } else { d[key] = value; }
            }
            return d;
        }

        private static OutsideTransit Reader(Func<Lines> lines, Action<string> log = null)
        {
            var mods = new Dictionary<string, Func<Lines>> { ["ferrymod"] = lines };
            return new OutsideTransit(name => name == OutsideTransit.Slot ? mods : null, log);
        }

        private static IReadOnlyList<OutsideLine> Read(params IDictionary<string, object>[] lines) => Reader(() => lines).Read();

        private static FerryText Words() => new(new TextFormatter(new English()), v => "$" + v.ToString("0", CultureInfo.InvariantCulture));

        [Fact]
        public void WithoutTheFerryModThereIsNothing()
        {
            Assert.Empty(new OutsideTransit(_ => null).Read());
            Assert.Empty(new OutsideTransit().Read());
            OutsideTransit away = new(_ => null);
            Assert.Empty(away.Read());
            Assert.False(away.Complete);   // No ferry mod is not the same as a mod with no lines
            OutsideTransit noLines = Reader(() => new IDictionary<string, object>[0]);
            Assert.Empty(noLines.Read());
            Assert.True(noLines.Complete);
            Assert.Empty(new OutsideTransit(_ => "another type").Read());
            Assert.Empty(new OutsideTransit(_ => throw new InvalidOperationException()).Read());
            Assert.Empty(FerryRules.Evaluate(Array.Empty<OutsideLine>(), null, out _, 5));
        }

        [Fact]
        public void ALineIsReadWithItsNumbersAndItsShape()
        {
            OutsideLine line = Assert.Single(Read(Line(7, ("name", "Bay <b>line</b>"), ("riders", 120), ("vehicles", 1), ("cost", 300f), ("income", 450.0),
                ("r", 1f), ("g", 0f), ("b", 0.5f))));
            Assert.Equal("ferrymod:7", line.Key);
            Assert.Equal("Bay bline/b", line.Name);   // No tag can reach the panel
            Assert.Equal((120, 1), (line.Riders, line.Vehicles));
            Assert.Equal((300.0, 450.0), (line.Cost, line.Income));
            Assert.Equal((TransitMode.Ferry, 7, 3, 2), (line.Shape.Mode, line.Shape.Number, line.Shape.Points.Count, line.Shape.Stops.Count));
            Assert.Equal((1f, 0f, 0.5f), (line.Shape.R, line.Shape.G, line.Shape.B));
            Assert.True(line.Shape.Id >= OutsideTransit.FirstId);
            Assert.Null(line.Shape.Stats);
        }

        [Fact]
        public void ANumberThatIsNotGivenIsNotZero()
        {
            OutsideLine line = Assert.Single(Read(Line(1, ("riders", double.NaN), ("cost", -4))));
            Assert.Null(line.Riders);
            Assert.Null(line.Cost);
            Assert.Null(line.Capacity);
            Assert.Equal("… riders · piers: 2", Words().Numbers(line));   // The riders come with the next monthly count
            Assert.Equal(string.Empty, Words().TimesAndMoney(line));
        }

        [Fact]
        public void ABadLineIsLeftOutAndTheOthersStay()
        {
            IReadOnlyList<OutsideLine> lines = Read(null, Line(1, ("id", null)), Line(2, ("mode", "tram")), Line(3, ("stops", null)), Line(4), Line(4), Line(5));
            Assert.Equal(new[] { 2, 4, 5 }, lines.Select(l => l.Shape.Number));   // 2.5.1: a mode this version does not know is another line, with neutral words
        }

        [Fact]
        public void ABadRouteDrawsNoLineButKeepsThePiers()
        {
            foreach (object route in new object[] { null, new[] { 1f, 2f }, new[] { 1f, 2f, 3f, 4f, 5f, float.NaN }, new[] { 1f, 2f, 3f, 4f, 5f, 6f, 7f } })
            {
                OutsideLine line = Assert.Single(Read(Line(1, ("route", route))));
                Assert.Empty(line.Shape.Points);
                Assert.Equal(2, line.Shape.Stops.Count);
            }
        }

        [Fact]
        public void TheIdOnTheMapStaysAndTheShapeKeyFollowsTheRoute()
        {
            float middle = 80f;
            OutsideTransit reader = Reader(() => new List<IDictionary<string, object>> { Line(3, ("route", new[] { 0f, 1f, 0f, 50f, 1f, middle, 100f, 1f, 0f })) });
            TransitLine first = reader.Read()[0].Shape;
            TransitLine same = reader.Read()[0].Shape;
            middle = 90f;
            TransitLine moved = reader.Read()[0].Shape;
            Assert.Equal((first.Id, first.ShapeKey), (same.Id, same.ShapeKey));
            Assert.Equal(first.Id, moved.Id);
            Assert.NotEqual(first.ShapeKey, moved.ShapeKey);
        }

        [Fact]
        public void AFailureKeepsTheLastLinesThreeTimesAndLogsOnce()
        {
            bool fail = false;
            var log = new List<string>();
            OutsideTransit reader = Reader(() => fail ? throw new InvalidOperationException("x") : new List<IDictionary<string, object>> { Line(1) }, log.Add);
            Assert.Single(reader.Read());
            fail = true;
            Assert.Equal(new[] { 1, 1, 1, 0 }, Enumerable.Range(0, 4).Select(_ => reader.Read().Count));
            Assert.Single(log);
            reader.Reset();
            Assert.Empty(reader.Read());
        }

        [Fact]
        public void NoWayOnTheWaterIsOneWarning()
        {
            Advice advice = Assert.Single(FerryRules.Evaluate(Read(Line(2, ("state", "noRoute"), ("riders", 0))), null, out _, 50));
            Assert.Equal("transit|Ferry|ferrymod:2|noRoute", advice.Id);
            Assert.Equal((Severity.Warning, Category.Transport), (advice.Severity, advice.Category));
            Assert.NotNull(advice.Target);
        }

        [Theory]
        [InlineData("running")]
        [InlineData("paused")]
        [InlineData("a later state")]
        [InlineData(null)]
        public void OtherStatesMakeNoCard(string state)
        {
            OutsideLine line = Read(Line(2, ("state", state), ("riders", 9)))[0];
            Assert.Equal(state == "running" ? OutsideLineState.Running : OutsideLineState.Paused, line.State);
            Assert.Empty(FerryRules.Evaluate(new[] { line }, null, out _, 50));
        }

        [Fact]
        public void AClosingLineMakesNoCard()
        {
            var stops = new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("connected", false)), Stop(2, 100f, 40f) };
            OutsideLine line = Read(Line(2, ("state", "paused"), ("closing", true), ("stops", stops)))[0];
            Assert.Empty(FerryRules.Evaluate(new[] { line }, null, out _, 50));
            Assert.StartsWith("closing · ", Words().Numbers(line));
            Assert.False(FerryText.NeedsAction(line));
        }

        [Fact]
        public void AClosedPierWithAStreetIsNotAMissingStreet()
        {
            var stops = new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("connected", true), ("open", false)), Stop(2, 100f, 40f) };
            OutsideLine line = Read(Line(2, ("state", "paused"), ("stops", stops)))[0];
            Assert.Empty(FerryRules.Evaluate(new[] { line }, null, out _, 50));
            Assert.Equal("This pier is closed.", Words().Pier(line, line.Stops[0]).Last());
        }

        [Fact]
        public void APierWithNoStreetIsAWarningAtThePier()
        {
            var stops = new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("connected", true)), Stop(2, 100f, 40f, ("connected", false)) };
            Advice advice = Assert.Single(FerryRules.Evaluate(Read(Line(2, ("state", "paused"), ("stops", stops))), null, out _, 50));
            Assert.EndsWith("|noStreet", advice.Id);
            Assert.Equal(new MapTarget(100f, 1f, 40f), advice.Target);
        }

        [Fact]
        public void NoRidersWaitsSixMonthsAndStartsAgainWithARider()
        {
            IReadOnlyList<OutsideLine> empty = Read(Line(2, ("riders", 0)));
            Assert.Empty(FerryRules.Evaluate(empty, null, out Dictionary<string, int> memory, 10));
            Assert.Empty(FerryRules.Evaluate(empty, memory, out memory, 15));
            Assert.Empty(FerryRules.Evaluate(empty, memory, out memory, -1));   // The month is not known: the memory stays
            Advice advice = Assert.Single(FerryRules.Evaluate(empty, memory, out memory, 16));
            Assert.Equal((Severity.Info, 6), (advice.Severity, (int)advice.Args[1]));
            Assert.Empty(FerryRules.Evaluate(Read(Line(2, ("riders", 1))), memory, out memory, 17));
            Assert.Empty(memory);
            Assert.Empty(FerryRules.Evaluate(Read(Line(2)), new Dictionary<string, int> { [empty[0].MemoryKey] = 1 }, out memory, 40));   // Riders not given: no card
            Assert.Equal(1, Assert.Single(memory).Value);
        }

        [Fact]
        public void ANewLineWithAnOldIdStartsWithNoPast()
        {
            _ = FerryRules.Evaluate(Read(Line(2, ("riders", 0))), null, out Dictionary<string, int> memory, 10);
            IReadOnlyList<OutsideLine> other = Read(Line(2, ("riders", 0), ("route", new[] { 0f, 1f, 0f, 50f, 1f, 80f, 300f, 1f, 0f })));
            Assert.Empty(FerryRules.Evaluate(other, memory, out memory, 30));
            Assert.Equal(30, Assert.Single(memory).Value);
            Assert.Empty(FerryRules.Evaluate(Array.Empty<OutsideLine>(), memory, out memory, 31));   // Gone from the list: forgotten
            Assert.Empty(memory);
        }

        [Fact]
        public void AFailedReadIsNotAMissingLine()
        {
            bool fail = false;
            OutsideTransit reader = Reader(() => fail ? throw new InvalidOperationException("x") : new List<IDictionary<string, object>> { Line(2, ("riders", 0)) });
            _ = FerryRules.Evaluate(reader.Read(), null, out Dictionary<string, int> memory, 10);
            fail = true;
            _ = FerryRules.Evaluate(reader.Read(), memory, out memory, 12);
            Assert.Equal(10, Assert.Single(memory).Value);
        }

        [Fact]
        public void OnlyAPathOfTheFerryModIsAFerryTrip()
        {
            var mods = new Dictionary<string, Func<int, bool>> { ["ferrymod"] = path => path == 4 ? true : path == 9 ? throw new InvalidOperationException() : false };
            var reader = new OutsideTransit(name => name == OutsideTransit.HouseholdSlot ? mods : null);
            var none = new List<OutsideLine>();
            Assert.Equal(new StoryTrip?[] { StoryTrip.Ferry, null, null, null }, new[] { 4, 5, 9, -1 }.Select(p => reader.TripOf(p, none)));
            Assert.Null(new OutsideTransit(_ => null).TripOf(4, none));
            Assert.Null(new OutsideTransit(_ => 7).TripOf(4, none));
        }

        [Theory]
        [InlineData("CityTransit", "GetPathTravelTime", true)]
        [InlineData("CityTransit", "CountBusRiders", true)]
        [InlineData("CityTransit", "UpdateCongestionData", false)]
        [InlineData("Another", "GetPathTravelTime", false)]
        [InlineData(null, "CountBusRiders", false)]
        public void OnlyTheTwoFerryPatchesAreKnownSafe(string assembly, string method, bool safe)
        {
            Assert.Equal(safe, CityAdvisor.src.Core.Robustness.PatchReport.IsKnownSafe(assembly, method));
        }

        [Fact]
        public void TheRowsHaveTheNumbersThatTheModGives()
        {
            OutsideLine line = Read(Line(2, ("riders", 120), ("vehicles", 1), ("capacity", 80), ("lengthMeters", 1400f), ("intervalSeconds", 290f), ("waiting", 12), ("onBoard", 30),
                ("cost", 300), ("income", 450)))[0];
            FerryText words = Words();
            Assert.Equal("Ferry 2", words.Name(line));
            Assert.Equal("120 riders · boats: 1 · places: 80 · piers: 2 · 1.4 km", words.Numbers(line));
            Assert.Equal("a boat every 5 min · waiting: 12 · on board: 30 · Tickets $450 · cost $300 · balance $150 a month", words.TimesAndMoney(line));
            Assert.Equal("Cost $300 a month", words.TimesAndMoney(Read(Line(2, ("cost", 300)))[0]));
            Assert.Equal("Free rides · cost $300 a month", words.TimesAndMoney(Read(Line(2, ("cost", 300), ("free", true)))[0]));
            Assert.StartsWith("no route · ", words.Numbers(Read(Line(2, ("state", "noRoute")))[0]));
        }

        [Fact]
        public void ThePierHasItsNameAndItsLine()
        {
            OutsideLine line = Read(Line(2, ("stops", new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("name", "North")), Stop(2, 9f, 9f) })))[0];
            Assert.Equal(new[] { "North", "Ferry 2 · … riders · piers: 2" }, Words().Pier(line, line.Stops[0]));
            Assert.Equal(new[] { "Ferry pier", "Ferry 2 · … riders · piers: 2" }, Words().Pier(line, line.Stops[1]));
        }

        /// <summary>2.4.0: a bus line whose route has a missing street comes with no loss and no route: it stays, with no advice about its speed.</summary>
        [Fact]
        public void ABusLineWithAMissingStreetGivesNoSpeedAdvice()
        {
            var line = new TransitLine
            {
                Id = 4, Number = 1, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(900f, 0f, 0f) }, Stops = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(900f, 0f, 0f) },
                Stats = new TransitLineStats { LineId = 4, Users = 50, Assigned = 2, Optimal = 2, Stops = 2, LengthMeters = 900f },
            };
            TransitAdviceResult result = TransitAdvisor.Evaluate(new TransitAdviceInput { Lines = new[] { line }, CongestionPasses = 100 });
            Assert.DoesNotContain(result.Cards, c => c.LineId == 4);
            Assert.True(result.State.Lines.ContainsKey(4));
            Assert.Empty(result.Detours);
        }

        [Fact]
        public void TheFerriesChangeNoOtherResultOfTheAnalysis()
        {
            SyntheticCity city = SyntheticCity.Build(500);
            AnalysisInput Input(IReadOnlyList<OutsideLine> ferries) => new()
            {
                Buildings = city.Buildings, City = city.City, LotNeeds = city.Needs, Services = city.Numbers,
                GameMonth = 50, Ferries = ferries, BusAdvice = new TransitAdviceInput(),
            };
            AnalysisOutput without = AnalysisPipeline.Run(Input(Array.Empty<OutsideLine>()));
            AnalysisOutput with = AnalysisPipeline.Run(Input(Read(Line(2, ("state", "noRoute")))));
            Assert.Null(with.Exception);
            Assert.Equal(without.Advice.Select(a => a.Id), with.Advice.Select(a => a.Id).Where(id => !id.StartsWith("transit|Ferry|")));
            Assert.Single(with.Advice, a => a.Id == "transit|Ferry|ferrymod:2|noRoute");
            Assert.Empty(with.TransitCounts);
        }
    }
}
