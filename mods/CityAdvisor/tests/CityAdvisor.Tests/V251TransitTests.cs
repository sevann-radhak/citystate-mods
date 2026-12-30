using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Yearly;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.5.1: cable cars and the other lines of City Transit: the kind of a line, its words, its cards, the home trip and the news.</summary>
    public class V251TransitTests
    {
        private sealed class Lang : ITextSource
        {
            private readonly Dictionary<string, string> texts;
            public Lang(Dictionary<string, string> texts) => this.texts = texts;
            public bool TryGet(string key, out string text) => texts.TryGetValue(key, out text);
        }

        private static FerryText Words(string file = "English.json") =>
            new(new TextFormatter(new Lang(LocFiles.Load(file))), v => "$" + v.ToString("0", CultureInfo.InvariantCulture));

        private static IDictionary<string, object> Stop(int id, float x, float z, params (string, object)[] more) =>
            With(new Dictionary<string, object> { ["id"] = id, ["x"] = x, ["y"] = 1f, ["z"] = z }, more);

        private static IDictionary<string, object> Line(int id, params (string, object)[] more) => With(new Dictionary<string, object>
        {
            ["id"] = id, ["kind"] = "cablecar", ["number"] = id, ["state"] = "running",
            ["route"] = new[] { 0f, 10f, 0f, 50f, 10f, 80f, 100f, 10f, 0f },
            ["stops"] = new List<IDictionary<string, object>> { Stop(1, 0f, 0f), Stop(2, 100f, 0f) },
        }, more);

        private static IDictionary<string, object> With(Dictionary<string, object> d, (string Key, object Value)[] more)
        {
            foreach ((string key, object value) in more)
            {
                if (value == null) { d.Remove(key); } else { d[key] = value; }
            }
            return d;
        }

        private static IReadOnlyList<OutsideLine> Read(params IDictionary<string, object>[] lines)
        {
            var mods = new Dictionary<string, Func<IList<IDictionary<string, object>>>> { ["cablemod"] = () => lines };
            return new OutsideTransit(name => name == OutsideTransit.Slot ? mods : null).Read();
        }

        private static readonly string[] Files = LocFiles.AllFiles().ToArray();

        // ---- 1. ModeOf

        [Theory]
        [InlineData("ferry", null, TransitMode.Ferry)]
        [InlineData("cablecar", null, TransitMode.CableCar)]
        [InlineData("CableCar", null, TransitMode.CableCar)]
        [InlineData("monorail", null, TransitMode.OtherLine)]
        [InlineData(null, "cablecar", TransitMode.CableCar)]
        [InlineData(null, "ferry", TransitMode.Ferry)]
        [InlineData("ferry", "cablecar", TransitMode.Ferry)]
        [InlineData("", "cablecar", TransitMode.CableCar)]
        [InlineData(null, "bus", TransitMode.OtherLine)]
        public void ModeOfReadsKindFirstAndKeepsAnyOtherLine(string kind, string mode, TransitMode expected)
        {
            Assert.Equal(expected, OutsideTransit.ModeOf(kind, mode));
        }

        [Fact]
        public void ALineWithNeitherKindNorModeIsLeftOut()
        {
            Assert.Null(OutsideTransit.ModeOf(null, null));
            Assert.Null(OutsideTransit.ModeOf("  ", ""));
            Assert.Empty(Read(Line(1, ("kind", null))));
        }

        // ---- 2. Full cable car, and ferries unchanged

        [Fact]
        public void ACableCarHasItsOwnWordsInEnglish()
        {
            OutsideLine line = Assert.Single(Read(Line(7, ("name", "Hill"), ("riders", 300), ("vehicles", 12), ("capacity", 120), ("intervalSeconds", 60.0))));
            FerryText words = Words();
            Assert.Equal(TransitMode.CableCar, line.Shape.Mode);
            Assert.Equal("Hill", words.Name(line));
            Assert.Null(words.State(line));
            Assert.Contains("cabins: 12", words.Numbers(line));
            Assert.Contains("stations: 2", words.Numbers(line));
            Assert.DoesNotContain("boats", words.Numbers(line));
            Assert.Equal("a cabin every 1 min", words.TimesAndMoney(line).Split(" · ")[0]);
        }

        [Fact]
        public void AFerryWithoutNewFieldsKeepsTheWordsOf250()
        {
            IDictionary<string, object> ferry = Line(3, ("kind", null), ("mode", "ferry"), ("vehicles", 2), ("capacity", 40), ("riders", 90));
            OutsideLine line = Assert.Single(Read(ferry));
            FerryText words = Words();
            Assert.Equal(TransitMode.Ferry, line.Shape.Mode);
            Assert.Contains("boats: 2", words.Numbers(line));
            Assert.Contains("piers: 2", words.Numbers(line));
            Assert.Equal("Ferry pier", words.Pier(line, line.Stops[0])[0]);
            Assert.Equal("Ferry 3", words.Name(line));
        }

        // ---- 3. Style: an id is never shown; a name is shown only when given

        [Fact]
        public void AStyleIdIsNeverShownButAStyleNameIs()
        {
            FerryText words = Words();
            OutsideLine withoutName = Assert.Single(Read(Line(1, ("style", "unknown_style_9"))));
            Assert.DoesNotContain("unknown_style_9", words.Numbers(withoutName));
            OutsideLine withName = Assert.Single(Read(Line(1, ("style", "unknown_style_9"), ("styleName", "Panorama"))));
            Assert.Contains("Panorama", words.Numbers(withName));
            Assert.DoesNotContain("unknown_style_9", words.Numbers(withName));
        }

        // ---- 4. Capacity is shown as it is

        [Fact]
        public void CapacityIsShownAsItIsNotMultiplied()
        {
            FerryText words = Words();
            OutsideLine line = Assert.Single(Read(Line(1, ("capacity", 120), ("vehicles", 12))));
            string numbers = words.Numbers(line);
            Assert.Contains("120", numbers);
            Assert.DoesNotContain("1440", numbers);
            OutsideLine none = Assert.Single(Read(Line(2, ("vehicles", 0))));
            Assert.Contains("cabins: 0", words.Numbers(none));
        }

        // ---- 5. Texts from the player and the mod are cleaned

        [Fact]
        public void TextsAreCleanedAndCut()
        {
            FerryText words = Words();
            OutsideLine line = Assert.Single(Read(Line(1, ("name", "<b>Hill {0}</b>\\ x"), ("reasonText", new string('a', 300)), ("state", "noRoute"))));
            string name = words.Name(line);
            Assert.Contains("Hill {0}", name);   // a player's text is never a format
            Assert.DoesNotContain("<", name);
            Assert.DoesNotContain("\\", name);
            Assert.Equal(OutsideTransit.MaxReason, words.Reason(line).Length);
            Assert.EndsWith("…", words.Reason(line));
            OutsideLine braces = Assert.Single(Read(Line(2, ("name", "{0}"))));
            Assert.Equal("{0}", words.Name(braces));
        }

        [Fact]
        public void ReasonWithTagsIsCleanAndAPlayerNameIsCutAt40()
        {
            OutsideLine line = Assert.Single(Read(Line(1, ("reasonText", "<i>Storm</i> at the station"), ("name", new string('n', 60)))));
            Assert.Equal("iStorm/i at the station", Words().Reason(line));
            Assert.Equal(OutsideTransit.MaxName, Words().Name(line).Length);
        }

        // ---- 6. Waiting per stop

        [Theory]
        [InlineData(0, 0)]
        [InlineData(14, 14)]
        [InlineData(-3, -1)]
        public void WaitingPerStopIsCountedOrNotTold(int given, int expectedOrMinus)
        {
            OutsideLine line = Assert.Single(Read(Line(1, ("stops", new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("waiting", given)), Stop(2, 100f, 0f) }))));
            int? waiting = line.Stops[0].Waiting;
            Assert.Equal(expectedOrMinus < 0 ? (int?)null : expectedOrMinus, waiting);
            Assert.Null(line.Stops[1].Waiting);
        }

        // ---- 7. Cards: cable car has its words; other lines have none

        [Fact]
        public void ACableCarWithoutRouteOrStreetOrRidersGetsItsCards()
        {
            var lines = new List<OutsideLine>
            {
                Assert.Single(Read(Line(1, ("state", "noRoute"), ("riders", 0)))),
                Assert.Single(Read(Line(2, ("stops", new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("connected", false)), Stop(2, 100f, 0f) })))),
            };
            var previous = new Dictionary<string, int>();
            IReadOnlyList<Advice> cards = FerryRules.Evaluate(lines, previous, out Dictionary<string, int> next, 0);
            Assert.Contains(cards, c => c.TitleKey == CableKeys.NoRouteTitle);
            Assert.Contains(cards, c => c.TitleKey == CableKeys.NoStreetTitle);
            Assert.Empty(next);
            var old = Read(Line(3, ("riders", 0), ("state", "running")));
            IReadOnlyList<Advice> later = FerryRules.Evaluate(old, new Dictionary<string, int> { [old[0].MemoryKey] = 0 }, out _, 60);
            Assert.Contains(later, c => c.TitleKey == FerryKeys.NoRidersTitle && c.FixKey == CableKeys.NoRidersFix);
        }

        [Fact]
        public void AnOtherLineGetsNoCardAtAll()
        {
            var lines = Read(Line(4, ("kind", "monorail"), ("state", "noRoute"), ("riders", 0),
                ("stops", new List<IDictionary<string, object>> { Stop(1, 0f, 0f, ("connected", false)), Stop(2, 100f, 0f) })));
            IReadOnlyList<Advice> cards = FerryRules.Evaluate(lines, new Dictionary<string, int> { [lines[0].MemoryKey] = 0 }, out Dictionary<string, int> next, 60);
            Assert.Empty(cards);
            Assert.Empty(next);
        }

        // ---- 8. TripOf

        private static readonly IReadOnlyList<OutsideLine> NoLines = new List<OutsideLine>();

        [Fact]
        public void TheVersionTwoAnswerDecidesFirst()
        {
            var v2 = new Dictionary<string, Func<int, string>> { ["a"] = p => p == 1 ? "ferry" : p == 2 ? "cablecar" : p == 3 ? "monorail" : null };
            var reader = new OutsideTransit(name => name == OutsideTransit.HouseholdModeSlot ? v2 : null);
            Assert.Equal(StoryTrip.Ferry, reader.TripOf(1, NoLines));
            Assert.Equal(StoryTrip.CableCar, reader.TripOf(2, NoLines));
            Assert.Equal(StoryTrip.OtherLine, reader.TripOf(3, NoLines));
            Assert.Null(reader.TripOf(4, NoLines));
            Assert.Null(reader.TripOf(-1, NoLines));
        }

        [Fact]
        public void AFailingVersionTwoCallAsksVersionOneOfThatModOnly()
        {
            var v2 = new Dictionary<string, Func<int, string>> { ["broken"] = _ => throw new InvalidOperationException() };
            var v1 = new Dictionary<string, Func<int, bool>> { ["broken"] = _ => true };
            var reader = new OutsideTransit(name => name == OutsideTransit.HouseholdModeSlot ? v2 : name == OutsideTransit.HouseholdSlot ? v1 : null);
            Assert.Equal(StoryTrip.Ferry, reader.TripOf(1, NoLines));   // no lines of that mod: ferry, as in 2.5.0
        }

        [Fact]
        public void ANullVersionTwoEntrySaysNothingAndItsVersionOneIsNotAsked()
        {
            var v2 = new Dictionary<string, Func<int, string>> { ["quiet"] = null };
            var v1 = new Dictionary<string, Func<int, bool>> { ["quiet"] = _ => throw new InvalidOperationException("must not be asked") };
            var reader = new OutsideTransit(name => name == OutsideTransit.HouseholdModeSlot ? v2 : name == OutsideTransit.HouseholdSlot ? v1 : null);
            Assert.Null(reader.TripOf(1, NoLines));
        }

        [Fact]
        public void VersionOneDecidesByTheKindsOfTheLinesOfThatMod()
        {
            var v1 = new Dictionary<string, Func<int, bool>> { ["cablemod"] = p => p == 1 };
            var reader = new OutsideTransit(name => name == OutsideTransit.HouseholdSlot ? v1 : null);
            var cable = Read(Line(1, ("route", null), ("state", "running")));
            var both = Read(Line(1), Line(2, ("kind", "ferry")));
            var lines = new List<OutsideLine>(cable);
            Assert.Equal(StoryTrip.CableCar, reader.TripOf(1, lines));
            lines = new List<OutsideLine>(both);
            Assert.Equal(StoryTrip.FerryOrCable, reader.TripOf(1, lines));
            Assert.Equal(StoryTrip.Ferry, reader.TripOf(1, NoLines));
        }

        // ---- 9. News: a new line of each kind, a known key is not news again

        [Fact]
        public void ANewLineOfEachKindIsNewsAndAKnownKeyIsNot()
        {
            var watch = new EventWatch();
            watch.Look(new WatchInput { Month = 5, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
                Ferries = Array.Empty<(string, int, string, TransitMode)>() });
            watch.Look(new WatchInput { Month = 6, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
                Ferries = new[] { ("m:1", 1, (string)null, TransitMode.Ferry) } });
            watch.Look(new WatchInput { Month = 7, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
                Ferries = new[] { ("m:1", 1, (string)null, TransitMode.CableCar), ("m:2", 2, "Hill", TransitMode.CableCar), ("m:3", 3, (string)null, TransitMode.OtherLine) } });
            Assert.Equal(new[] { CityEventKind.NewCableCar, CityEventKind.NewOtherLine },
                watch.Events.Where(e => e.Month == 7).Select(e => e.Kind));
            Assert.Equal(2, watch.Events.Count(e => e.Month == 7));
        }

        [Fact]
        public void TheNewKindsAreSavedAndReadBack()
        {
            var history = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            history.Watch.Look(new WatchInput { Month = 5, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
                Ferries = Array.Empty<(string, int, string, TransitMode)>() });
            history.Watch.Look(new WatchInput { Month = 6, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
                Ferries = new[] { ("m:2", 2, "Hill", TransitMode.CableCar), ("m:3", 3, (string)null, TransitMode.OtherLine) } });
            string json = HistoryJson.Write(history.ToFile());
            var back = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            back.Restore(HistoryJson.Read(json));
            Assert.Equal(new[] { 14, 15 }, back.Watch.Events.Select(e => (int)e.Kind));
        }

        [Fact]
        public void ThePaperWritesTheNewKindsForEveryLanguage()
        {
            foreach (string file in Files)
            {
                var texts = LocFiles.Load(file);
                Assert.True(texts.ContainsKey(PaperKeys.EventCable), file);
                Assert.True(texts.ContainsKey(PaperKeys.EventOtherLine), file);
            }
        }

        // ---- 10. Settings of 2.5.0 have no entry for cable cars: both choices are on

        [Fact]
        public void ASettingsListOfVersion250GivesCableCarsBothChoicesOn()
        {
            var old = new List<TransitLayerSettings> { new() { mode = (int)TransitMode.Ferry, showLines = false } };
            TransitLayerSettings cable = TransitLayerSettings.For(old, TransitMode.CableCar);
            Assert.True(cable.showLines);
            Assert.True(cable.showStops);
            Assert.False(TransitLayerSettings.For(old, TransitMode.Ferry).showLines);
        }

        // ---- 11. A line of an unknown kind, from start to end, in every language

        [Fact]
        public void AnOtherLineShowsNeutralWordsInEveryLanguage()
        {
            var line = Assert.Single(Read(Line(9, ("kind", "monorail"), ("name", null), ("styleName", "Sky"), ("vehicles", 3), ("capacity", 30),
                ("reasonText", "Storm"), ("riders", 40), ("intervalSeconds", 120.0))));
            foreach (string file in Files)
            {
                FerryText words = Words(file);
                string all = string.Join(" | ", new[] { words.Name(line), words.Numbers(line), words.TimesAndMoney(line), words.Reason(line) }
                    .Concat(line.Stops.Select((s, i) => words.StopRow(line, s, i))));
                Assert.False(string.IsNullOrWhiteSpace(all), file);
                Assert.DoesNotContain("monorail", all, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("{", all, StringComparison.Ordinal);
            }
            FerryText en = Words();
            string englishAll = en.Name(line) + en.Numbers(line) + en.TimesAndMoney(line);
            Assert.DoesNotContain("ferry", englishAll, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("boat", englishAll, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cabin", englishAll, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cable", englishAll, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Line 9", en.Name(line));
        }

        // ---- 12. The home sentence of each new trip, in every language

        [Theory]
        [InlineData(StoryTrip.CableCar, 600f)]
        [InlineData(StoryTrip.FerryOrCable, 600f)]
        [InlineData(StoryTrip.OtherLine, 600f)]
        public void EachNewTripSaysItsSentenceInEveryLanguage(StoryTrip trip, float seconds)
        {
            int minutes = (int)Math.Round(seconds / 60f, MidpointRounding.AwayFromZero);
            string key = trip == StoryTrip.CableCar ? CableKeys.Story : trip == StoryTrip.FerryOrCable ? FerryKeys.StoryEither : OtherLineKeys.Story;
            foreach (string file in Files)
            {
                var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
                var input = new HomeStoryInput
                {
                    Name = "F", Members = 2, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Office, Trip = trip, TripSeconds = seconds,
                    PrimaryLot = -1, HighSchoolLot = -1, Class = HomeClass.Low,
                };
                HomeStoryModel m = HomeStoryBuilder.Build(input, null, formatter);
                Assert.Contains(formatter.Get(key, minutes), m.Story);   // through the home story model, so the words reach the card
            }
        }

        [Fact]
        public void APlayersNameWithAccentsOrBracesIsNeverAFormat()
        {
            // "São João" and "La {0} y {" are names a player can type: they reach the cards and the newspaper as they are.
            foreach (string name in new[] { "São João", "La {0} y {" })
            {
                OutsideLine line = Assert.Single(Read(Line(5, ("name", name), ("state", "noRoute"), ("riders", 0))));
                Assert.Equal(name, FerryText.NameOf(line) as string);
                IReadOnlyList<Advice> cards = FerryRules.Evaluate(new List<OutsideLine> { line }, new Dictionary<string, int>(), out _, 0);
                Advice noRoute = Assert.Single(cards.Where(c => c.TitleKey == CableKeys.NoRouteTitle));
                foreach (string file in Files)
                {
                    var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
                    string title = formatter.Get(noRoute.TitleKey, noRoute.Args.ToArray());
                    Assert.Contains(name, title);   // the words of the card, in every language
                    Assert.Contains(name, formatter.Get(PaperKeys.EventCable, name));   // the newspaper
                }
            }
        }

        [Fact]
        public void TwoStopsOfOneLineWithTheSameNameGetTheirOrder()
        {
            OutsideLine line = Assert.Single(Read(Line(6, ("stops", new List<IDictionary<string, object>>
            {
                Stop(1, 0f, 0f, ("name", "Centre")), Stop(2, 100f, 0f, ("name", "Centre")), Stop(3, 200f, 0f, ("name", "Harbour")),
            }))));
            FerryText words = Words();
            Assert.Equal("Centre (1)", words.StopRow(line, line.Stops[0], 0).Split(" · ")[0]);
            Assert.Equal("Centre (2)", words.StopRow(line, line.Stops[1], 1).Split(" · ")[0]);
            Assert.Equal("Harbour", words.StopRow(line, line.Stops[2], 2).Split(" · ")[0]);
        }
    }
}
