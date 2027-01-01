using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.Yearly;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.7.0 part B: the news of other mods in their own box, the repeats, the figures of other mods, and the history file.</summary>
    public class V270PaperTests
    {
        private static YearEdition Edition(IEnumerable<CityEvent> events = null, IEnumerable<OutsideYearRow> rows = null) => new()
        {
            Year = 11,
            Residents = new double?[CityCharts.Points],
            Events = (events ?? Enumerable.Empty<CityEvent>()).OrderBy(e => e.Month).ToList(),
            OtherRows = (rows ?? Enumerable.Empty<OutsideYearRow>()).ToList(),
        };

        private static CityEvent Other(int month, string same = null, double weight = 1, string text = "Other news", string tag = "other") =>
            new(month, CityEventKind.OtherMod, 0, weight, text, tag, same);

        private static PaperTexts Texts()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            formatter.SetLanguage("English");
            return new PaperTexts(formatter, m => "$" + m.ToString("0", CultureInfo.InvariantCulture), t => "School");
        }

        [Fact]
        public void ARepeatOfTheCityOwnNewsIsLeftOut()
        {
            CityEvent star = new(3, CityEventKind.Star, 0, 4);
            var kept = YearEditor.WithoutRepeats(new[] { star, Other(3, "star"), Other(5, "debt"), Other(6, "residents") }).ToList();
            Assert.Contains(star, kept);
            Assert.DoesNotContain(kept, x => x.Kind == CityEventKind.OtherMod && x.Same == "star");   // its own star exists
            Assert.Contains(kept, x => x.Same == "debt");                                              // no own debt news: kept
            Assert.Contains(kept, x => x.Same == "residents");
        }

        [Fact]
        public void ALineRepeatUsesAnyOwnLineKind()
        {
            var own = new CityEvent(2, CityEventKind.NewFerry, 1001, 0, "Pier");
            var kept = YearEditor.WithoutRepeats(new[] { own, Other(2, "line"), Other(3, "other") }).ToList();
            Assert.DoesNotContain(kept, x => x.Same == "line");
            Assert.Contains(kept, x => x.Same == "other");   // a topic the mod does not say it repeats is never compared
        }

        [Fact]
        public void NewsOfOtherModsGetTheirOwnBoxAndTheCityKeepsItsSix()
        {
            var city = Enumerable.Range(1, 7).Select(i => new CityEvent(i, CityEventKind.NewBuilding, 5)).ToList();
            var others = Enumerable.Range(1, 6).Select(i => Other(i, null, weight: i % 3 + 1, text: "News " + i)).ToList();
            PaperPlan plan = YearEditor.Plan(Edition(city.Concat(others)));
            Assert.True(plan.Events.Count <= YearEditor.MaxEvents);
            Assert.DoesNotContain(plan.Events, p => p.First.Kind == CityEventKind.OtherMod);
            Assert.True(plan.Others.Count <= YearEditor.MaxOthers);
            Assert.All(plan.Others, p => Assert.Equal(CityEventKind.OtherMod, p.First.Kind));
            Assert.Equal(plan.Others.Select(p => p.First.Month).OrderBy(m => m), plan.Others.Select(p => p.First.Month));   // in month order
        }

        [Fact]
        public void AnEditionWithoutOtherModsKeepsTheSameLines()
        {
            var city = Enumerable.Range(1, 3).Select(i => new CityEvent(i, CityEventKind.NewBuilding, 5)).ToList();
            PaperPlan plan = YearEditor.Plan(Edition(city));
            Assert.Empty(plan.Others);
            Assert.Equal(3, plan.Events.Sum(p => p.Count));
        }

        [Fact]
        public void TheFiguresOfOtherModsEndTheNumbersWithTheirValueOnly()
        {
            var rows = new[]
            {
                new OutsideYearRow("medals", "Medals", 6, "count", true),
                new OutsideYearRow("income", "Income", 1200, "money", false),
            };
            PaperRow medals = Texts().Write(Edition(rows: rows), "Town").Rows.Single(r => r.Name == "Medals");
            Assert.Equal(string.Empty, medals.Start);
            Assert.Equal(string.Empty, medals.End);
            Assert.Equal("6", medals.Change);
            Assert.Equal(1, medals.Mood);
            PaperRow income = Texts().Write(Edition(rows: rows), "Town").Rows.Single(r => r.Name == "Income");
            Assert.Equal(0, income.Mood);   // not good: no colour
            Assert.Equal("$1200", income.Change);
        }

        [Fact]
        public void AnEditionWithoutFiguresHasNoRowAndNoBox()
        {
            Paper paper = Texts().Write(Edition(), "Town");
            Assert.Empty(paper.Others);
            Assert.DoesNotContain(paper.Rows, r => r.Name == "Medals");
        }

        [Fact]
        public void ASavedEditionKeepsTagsSameAndFiguresAndDropsDamagedFigures()
        {
            var edition = Edition(new[] { Other(3, "star", 2, "Five stars", "fire") }, new[] { new OutsideYearRow("m", "Medals", 2, "count", true) });
            var archive = new YearArchive();
            archive.Add(edition);
            var file = new HistoryFile();
            YearlyFile.Save(file, new EventWatch(), archive);
            file.papers[0].other.Add(new HistoryOther { id = "bad", name = "Odd", value = 3, unit = "stars" });   // unknown unit: dropped
            file.papers[0].other.Add(new HistoryOther { id = "zero", name = "Zero", value = 0, unit = "count" });   // a 0 is not printed: dropped
            HistoryFile loaded = HistoryJson.Read(HistoryJson.Write(file));

            var restored = new YearArchive();
            YearlyFile.Restore(loaded, new EventWatch(), restored);
            YearEdition e = restored.Latest;
            OutsideYearRow row = Assert.Single(e.OtherRows);
            Assert.Equal("m", row.Id);
            Assert.True(row.Good);
            CityEvent saved = Assert.Single(e.Events);
            Assert.Equal("fire", saved.Tag);
            Assert.Equal("star", saved.Same);
        }

        [Fact]
        public void AHistoryFileFrom250ReadsWithoutTagsOrFigures()
        {
            const string json = "{\"version\":5,\"events\":[{\"month\":3,\"kind\":12,\"subject\":0,\"value\":2,\"text\":\"Old news\"}],"
                + "\"papers\":[{\"year\":0,\"read\":true,\"bankrupt\":false,\"values\":[],\"residents\":[],\"flowMonths\":0,\"redMonths\":0,\"checks\":0,"
                + "\"problems\":[],\"critical\":[],\"events\":[]}]}";
            HistoryFile file = HistoryJson.Read(json);
            HistoryEvent e = Assert.Single(file.events);
            Assert.Null(e.tag);
            Assert.Null(e.same);
            Assert.Empty(file.papers[0].other);
        }
    }
}
