using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Yearly;
using Xunit;
using TransitModeAlias = CityAdvisor.src.Core.Transit.TransitMode;

namespace CityAdvisor.Tests
{
    /// <summary>2.5.1 (corrección): a new build of the other mod notes its lines and tells no news; the source is kept with the city.</summary>
    public class V251PeriodicoTests
    {
        private static WatchInput Month(int month, string source, params (string Key, int Number, string Name, TransitModeAlias Mode)[] ferries) => new()
        {
            Month = month, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0],
            Ferries = ferries, FerrySource = source,
        };

        private static (string, int, string, TransitModeAlias) Cable(string key, int number, string name = null) => (key, number, name, TransitModeAlias.CableCar);

        [Fact]
        public void ASaveWithAnEmptyListAndAnOldCableCarOnlyNotesIt()
        {
            // The 2.5.0 save has "ferries": [] (the cable car was not sent then). Its source is not known: no news for the old line.
            var watch = new EventWatch();
            watch.Restore(Enumerable.Empty<CityEvent>(), null, null, null, Enumerable.Empty<string>(), null);
            watch.Look(Month(6, "A", Cable("m:1", 1, "Old")));
            Assert.Empty(watch.Events);
            watch.Look(Month(7, "A", Cable("m:1", 1, "Old")));
            Assert.Empty(watch.Events);
        }

        [Fact]
        public void ANewBuildOfTheOtherModNotesItsLinesAndTheNextNewLineIsNews()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, "A", Cable("m:1", 1)));
            watch.Look(Month(6, "B", Cable("m:1", 1), Cable("m:2", 2, "Hill")));   // the corrected build: noted only
            Assert.Empty(watch.Events);
            watch.Look(Month(7, "B", Cable("m:1", 1), Cable("m:2", 2, "Hill"), Cable("m:3", 3, "North")));   // built after the update
            Assert.Equal(new[] { CityEventKind.NewCableCar }, watch.Events.Select(e => e.Kind));
            Assert.Equal(3, watch.Events.Single().Subject);
        }

        [Fact]
        public void TheFirstLineOfTheCityAfterAnUpdateIsNews()
        {
            var watch = new EventWatch();
            watch.Restore(Enumerable.Empty<CityEvent>(), null, null, null, Enumerable.Empty<string>(), "A");
            watch.Look(Month(6, "A"));
            watch.Look(Month(7, "A", Cable("m:9", 9, "First")));
            Assert.Equal(new[] { CityEventKind.NewCableCar }, watch.Events.Select(e => e.Kind));
        }

        [Fact]
        public void AModThatIsAwayAndBackWithTheSameSourceGivesNoFalseNews()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, "A", Cable("m:1", 1)));
            watch.Look(new WatchInput { Month = 6, Buildings = Array.Empty<WatchedBuilding>(), Lines = new (int, int)[0], Ferries = null, FerrySource = null });
            watch.Look(Month(7, "A", Cable("m:1", 1)));
            Assert.Empty(watch.Events);
        }

        [Fact]
        public void TheSourceIsSavedAndReadBackAndAFileWithoutItReadsAsNotKnown()
        {
            var history = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            history.Watch.Look(Month(5, "build-1"));
            string json = HistoryJson.Write(history.ToFile());
            var back = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            back.Restore(HistoryJson.Read(json));
            Assert.Equal("build-1", back.Watch.FerrySource);

            var none = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            none.Watch.Look(Month(5, null));
            string plain = HistoryJson.Write(none.ToFile());
            Assert.DoesNotContain("ferrySource", plain);
            var old = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            old.Restore(HistoryJson.Read(plain));
            Assert.Null(old.Watch.FerrySource);
        }

        [Fact]
        public void AnUnknownKeyInTheWatchIsSkipped()
        {
            var history = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            history.Watch.Look(Month(5, "A", Cable("m:1", 1)));
            string json = HistoryJson.Write(history.ToFile());
            string future = json.Replace("\"watch\":{", "\"watch\":{\"futureKey\":[1,2,3],");
            Assert.NotEqual(json, future);
            var back = new CityHistory(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());
            back.Restore(HistoryJson.Read(future));
            Assert.Equal("A", back.Watch.FerrySource);
            Assert.Equal(new[] { "m:1" }, back.Watch.Ferries);
        }

        [Fact]
        public void TheSourceNamesEachModByIdInOrderAndNothingWithoutMods()
        {
            Func<IList<IDictionary<string, object>>> one = () => new List<IDictionary<string, object>>();
            Func<IList<IDictionary<string, object>>> two = () => new List<IDictionary<string, object>>();
            var both = new Dictionary<string, Func<IList<IDictionary<string, object>>>> { ["zeta"] = two, ["alpha"] = one };
            var reader = new OutsideTransit(name => name == OutsideTransit.Slot ? both : null);
            reader.Read();
            string source = reader.Source;
            Assert.NotNull(source);
            Assert.StartsWith("reader" + OutsideTransit.ReaderVersion + ";alpha=", source);
            Assert.Contains(";zeta=", source);
            Assert.True(source.IndexOf("alpha=", StringComparison.Ordinal) < source.IndexOf("zeta=", StringComparison.Ordinal));
            reader.Read();
            Assert.Equal(source, reader.Source);   // the same build gives the same source

            var none = new OutsideTransit(_ => null);
            none.Read();
            Assert.Null(none.Source);
        }
    }
}
