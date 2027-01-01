using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.Yearly;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.7.0 part A: the readers of the status rows, the year figures and the events that carry a kind and a topic.</summary>
    public class V270OutsideTests
    {
        private static Dictionary<string, object> Row(params (string, object)[] pairs)
        {
            var d = new Dictionary<string, object>();
            foreach ((string k, object v) in pairs)
            {
                d[k] = v;
            }
            return d;
        }

        private static Func<string, object> Slot(string name, object value) => key => key == name ? value : null;

        private static Dictionary<string, Func<IList<IDictionary<string, object>>>> Mod(string id, Func<IList<IDictionary<string, object>>> rows) =>
            new() { [id] = rows };

        private static Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>> YearMod(string id,
            Func<int, int, IList<IDictionary<string, object>>> rows) => new() { [id] = rows };

        private static IList<IDictionary<string, object>> Rows(params IDictionary<string, object>[] rows) => rows.ToList();

        private static IDictionary<string, object> Challenge(string id = "c1") =>
            Row(("id", id), ("kind", "challenge"), ("name", "Bridges"), ("state", "building"), ("level", 2), ("progress", 0.5));

        [Fact]
        public void StatusIsEmptyWithoutTheSlotOrWithAnotherType()
        {
            Assert.Empty(new OutsideStatus(Slot("other", null)).Read());
            Assert.Empty(new OutsideStatus(Slot(OutsideStatus.Slot, "not a dictionary")).Read());
        }

        [Fact]
        public void StatusKeepsAValidRowAndDropsRowsWithoutIdKindOrName()
        {
            var mod = Mod("cc", () => Rows(Challenge(), Row(("kind", "k"), ("name", "n")), Row(("id", "x"), ("name", "n")), Row(("id", "y"), ("kind", "k"))));
            IReadOnlyList<StatusRow> rows = new OutsideStatus(Slot(OutsideStatus.Slot, mod)).Read();
            StatusRow r = Assert.Single(rows);
            Assert.Equal("c1", r.Id);
            Assert.Equal("Bridges", r.Name);
            Assert.Equal(2, r.Level);
            Assert.Equal(0.5, r.Progress);
            Assert.Equal("cc", r.ModId);
        }

        [Fact]
        public void StatusLevelAndProgressMustBeWholeAndInRange()
        {
            var mod = Mod("cc", () => Rows(Row(("id", "a"), ("kind", "k"), ("name", "n"), ("level", 2.5), ("progress", 1.5)),
                Row(("id", "b"), ("kind", "k"), ("name", "n"), ("progress", 1.0)), Row(("id", "c"), ("kind", "k"), ("name", "n"), ("progress", double.NaN))));
            var rows = new OutsideStatus(Slot(OutsideStatus.Slot, mod)).Read();
            Assert.Null(rows[0].Level);
            Assert.Null(rows[0].Progress);
            Assert.Equal(1.0, rows[1].Progress);
            Assert.Null(rows[2].Progress);
        }

        [Fact]
        public void StatusPositionNeedsXAndZAndYIsOptional()
        {
            var mod = Mod("cc", () => Rows(
                Row(("id", "both"), ("kind", "k"), ("name", "n"), ("x", 10f), ("z", 20f)),
                Row(("id", "withY"), ("kind", "k"), ("name", "n"), ("x", 10L), ("y", 5.0), ("z", 20.0)),
                Row(("id", "onlyX"), ("kind", "k"), ("name", "n"), ("x", 10)),
                Row(("id", "nan"), ("kind", "k"), ("name", "n"), ("x", double.NaN), ("z", 2.0))));
            var rows = new OutsideStatus(Slot(OutsideStatus.Slot, mod)).Read();
            Assert.True(double.IsNaN(rows[0].At.Value.Y));
            Assert.Equal(5f, rows[1].At.Value.Y);
            Assert.Equal(20f, rows[1].At.Value.Z);
            Assert.Null(rows[2].At);
            Assert.Null(rows[3].At);
        }

        [Fact]
        public void StatusReadsMoneyTotalAndStripsTags()
        {
            var mod = Mod("cc", () => Rows(
                Row(("id", "mod"), ("kind", "mod"), ("name", "<b>City</b> Challenges"), ("money", 1200L), ("total", 3500.5), ("benefit", "Industry"))));
            var r = Assert.Single(new OutsideStatus(Slot(OutsideStatus.Slot, mod)).Read());
            Assert.Equal("bCity/b Challenges", r.Name);   // the brackets go, as in the events; no tag is shown
            Assert.DoesNotContain("<", r.Name);
            Assert.Equal(1200.0, r.Money);
            Assert.Equal(3500.5, r.Total);
            Assert.Equal("Industry", r.Benefit);
        }

        [Fact]
        public void StatusKeepsAtMostOneHundredRows()
        {
            var many = Enumerable.Range(0, 150).Select(i => (IDictionary<string, object>)Challenge("c" + i)).ToList();
            var mod = Mod("cc", () => many);
            Assert.Equal(OutsideStatus.MaxRows, new OutsideStatus(Slot(OutsideStatus.Slot, mod)).Read().Count);
        }

        [Fact]
        public void StatusKeepsTheLastGoodRowsForThreeFailuresOnly()
        {
            int calls = 0;
            var mod = Mod("cc", () =>
            {
                calls++;
                if (calls == 1) return Rows(Challenge());
                throw new InvalidOperationException("boom");
            });
            var reader = new OutsideStatus(Slot(OutsideStatus.Slot, mod));
            Assert.Single(reader.Read());   // 1: good
            Assert.Single(reader.Read());   // 2: failure 1, kept
            Assert.Single(reader.Read());   // 3: failure 2, kept
            Assert.Single(reader.Read());   // 4: failure 3, kept
            Assert.Empty(reader.Read());    // 5: failure 4, dropped
        }

        [Fact]
        public void StatusFailingModDoesNotStopTheOtherMod()
        {
            var both = new Dictionary<string, Func<IList<IDictionary<string, object>>>>
            {
                ["bad"] = () => throw new InvalidOperationException("boom"),
                ["good"] = () => Rows(Challenge("g")),
            };
            var rows = new OutsideStatus(Slot(OutsideStatus.Slot, both)).Read();
            StatusRow r = Assert.Single(rows);
            Assert.Equal("good", r.ModId);
        }

        [Fact]
        public void StatusResetForgetsTheLastGoodRows()
        {
            int calls = 0;
            var mod = Mod("cc", () => { calls++; if (calls == 1) return Rows(Challenge()); throw new InvalidOperationException("x"); });
            var reader = new OutsideStatus(Slot(OutsideStatus.Slot, mod));
            reader.Read();
            reader.Reset();
            Assert.Empty(reader.Read());
        }

        [Fact]
        public void YearKeepsValidFiguresAndDropsZeroAndUnknownUnits()
        {
            var mod = YearMod("fd", (f, t) => Rows(
                Row(("id", "medals"), ("name", "Medals"), ("value", 6.0), ("unit", "count"), ("good", true)),
                Row(("id", "zero"), ("name", "Zero"), ("value", 0.0), ("unit", "count")),
                Row(("id", "unit"), ("name", "Odd"), ("value", 3L), ("unit", "stars")),
                Row(("id", "money"), ("name", "Income"), ("value", 1200L), ("unit", "money"))));
            var rows = OutsideYear.Read(0, 11, Slot(OutsideYear.Slot, mod));
            Assert.Equal(2, rows.Count);
            Assert.Equal("medals", rows[0].Id);
            Assert.True(rows[0].Good);
            Assert.Equal(1200.0, rows[1].Value);
            Assert.False(rows[1].Good);
        }

        [Fact]
        public void YearAtMostFourFiguresForEachMod()
        {
            var mod = YearMod("fd", (f, t) => Enumerable.Range(0, 9).Select(i => (IDictionary<string, object>)Row(("id", "f" + i), ("name", "n"), ("value", 1), ("unit", "count"))).ToList());
            Assert.Equal(OutsideYear.MaxPerMod, OutsideYear.Read(0, 11, Slot(OutsideYear.Slot, mod)).Count);
        }

        [Fact]
        public void YearIsEmptyWithoutTheSlotAndSurvivesAFailingMod()
        {
            Assert.Empty(OutsideYear.Read(0, 11, Slot("other", null)));
            var both = new Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>>
            {
                ["bad"] = (f, t) => throw new InvalidOperationException("boom"),
                ["good"] = (f, t) => Rows(Row(("id", "x"), ("name", "n"), ("value", 2.5), ("unit", "money"))),
            };
            var rows = OutsideYear.Read(0, 11, Slot(OutsideYear.Slot, both));
            Assert.Equal("x", Assert.Single(rows).Id);
        }

        [Fact]
        public void EventsCarryTheOptionalKindAndSame()
        {
            var mod = new Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>>
            {
                ["cc"] = (f, t) => Rows(
                    Row(("month", 5), ("text", "A star"), ("weight", 2), ("kind", "other"), ("same", "star")),
                    Row(("month", 6), ("text", "Old news"), ("weight", 1))),
            };
            var events = OutsideEvents.Read(0, 11, Slot(OutsideEvents.Slot, mod));
            Assert.Equal(2, events.Count);
            Assert.Equal("star", events.Single(e => e.Month == 5).Same);
            Assert.Equal("other", events.Single(e => e.Month == 5).Tag);
            Assert.Null(events.Single(e => e.Month == 6).Tag);
            Assert.Null(events.Single(e => e.Month == 6).Same);
        }

        [Fact]
        public void EventsWithoutTheNewFieldsStillWork()
        {
            var mod = new Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>>
            {
                ["old"] = (f, t) => Rows(Row(("month", 3), ("text", "Medal"), ("weight", 3))),
            };
            var e = Assert.Single(OutsideEvents.Read(0, 11, Slot(OutsideEvents.Slot, mod)));
            Assert.Equal(3, e.Value);
            Assert.Equal("Medal", e.Text);
        }
    }
}
