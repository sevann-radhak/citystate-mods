using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Yearly;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.5.0: the yearly paper: the events, the edition, the rules of the front page, the texts and the save file.</summary>
    public class YearlyTests
    {
        // ---------- Helpers ----------

        private static WatchedBuilding School(int lot, int floors = 2, bool busy = false) => new(lot, 7, floors, busy);

        private static WatchInput Month(int month, params WatchedBuilding[] buildings) => new() { Month = month, Buildings = buildings, Lines = new (int, int)[0] };

        private static double?[] Line(double from, double to) => Enumerable.Range(0, 13).Select(i => (double?)(from + ((to - from) * i / 12.0))).ToArray();

        private static GameYear Game(params (YearTopic Topic, double From, double To)[] scores) => new()
        {
            Scores = new[] { YearTopic.CleanAir, YearTopic.Power, YearTopic.Water }.Select(t => (Topic: t, From: 80.0, To: 80.0)).Where(d => scores.All(s => s.Topic != d.Topic))
                .Concat(scores).ToDictionary(s => s.Topic, s => Line(s.From, s.To)),
        };

        private static List<CitySample> Samples(int year, int from, int to, double flow = 100.0, Func<int, int[]> levels = null) => Enumerable.Range(0, 13)
            .Select(i => new CitySample(from + ((to - from) * i / 12), 0.0, 0.0, flow, 1000.0 + i) { Month = (year * 12) + i, Levels = levels?.Invoke(i) }).ToList();

        private static YearEdition Edition(GameYear game = null, List<CitySample> samples = null, IEnumerable<CityEvent> events = null, bool bankrupt = false, int year = 11) =>
            YearBuilder.Build(year, game ?? Game(), samples ?? Samples(year, 10_000, 10_100), events, bankrupt);

        private static CityHistory NewHistory() => new(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());

        private static PaperTexts Texts(string language = "English")
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            formatter.SetLanguage(language);
            return new PaperTexts(formatter, m => "$" + m.ToString("0"), t => "School");
        }

        // ---------- The events ----------

        [Fact]
        public void TheFirstLookIsNotNews()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, School(1), School(2)) with { Residents = 60_000, Debt = 500.0, Bankrupt = true, Lines = new[] { (1, 1) } });
            Assert.Empty(watch.Events);
        }

        [Fact]
        public void ANewBuildingIsNewsAndTheFirstOfItsTypeIsBiggerNews()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, School(1)));
            watch.Look(Month(6, School(1), School(2), new WatchedBuilding(3, 9, 1, false)));
            Assert.Equal(new[] { new CityEvent(6, CityEventKind.NewBuilding, 7), new CityEvent(6, CityEventKind.FirstBuilding, 9) }, watch.Events);
        }

        [Fact]
        public void ABuildingUnderConstructionWaitsForItsOpening()
        {
            var watch = new EventWatch();
            watch.Look(Month(5));
            watch.Look(Month(6, School(1, busy: true)));
            Assert.Empty(watch.Events);
            watch.Look(Month(7, School(1)));
            Assert.Equal(new CityEvent(7, CityEventKind.FirstBuilding, 7), Assert.Single(watch.Events));
        }

        [Fact]
        public void AnExpansionIsToldOnceWhenItIsDone()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, School(1, 2)));
            watch.Look(Month(6, School(1, 4, busy: true)));
            Assert.Empty(watch.Events);
            watch.Look(Month(7, School(1, 4)));
            watch.Look(Month(8, School(1, 4)));
            Assert.Equal(new CityEvent(7, CityEventKind.Expanded, 7), Assert.Single(watch.Events));
        }

        [Fact]
        public void ARemovedBuildingIsNewsButAnEmptyReadIsNot()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, School(1), School(2)));
            watch.Look(Month(6));
            Assert.Empty(watch.Events);
            watch.Look(Month(7, School(1)));
            Assert.Equal(new CityEvent(7, CityEventKind.Removed, 7), Assert.Single(watch.Events));
        }

        [Fact]
        public void ALotNumberUsedAgainIsAnotherBuilding()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, new WatchedBuilding(1, 7, 2, false, 100f, 100f)));
            watch.Look(Month(6, new WatchedBuilding(1, 7, 4, false, 102f, 100f)));   // The same building, expanded
            watch.Look(Month(7, new WatchedBuilding(1, 7, 4, false, 900f, 100f)));   // Another one
            watch.Look(Month(8, new WatchedBuilding(1, 9, 4, false, 900f, 100f)));   // Another type
            Assert.Equal(new[] { CityEventKind.Expanded, CityEventKind.NewBuilding, CityEventKind.Removed, CityEventKind.FirstBuilding, CityEventKind.Removed }, watch.Events.Select(e => e.Kind));
        }

        [Fact]
        public void TheFirstLookFindsTheBuildingsOfTheLastTwoYears()
        {
            WatchedBuilding Built(int lot, int month) => new(lot, 7, 2, false, lot * 100f, 0f, month);
            var watch = new EventWatch();
            watch.Look(Month(100, Built(1, 20), Built(2, 90), Built(3, 100)));
            Assert.Equal(new[] { new CityEvent(90, CityEventKind.NewBuilding, 7), new CityEvent(100, CityEventKind.NewBuilding, 7) }, watch.Events);
            watch.Look(Month(106, Built(1, 20), Built(2, 90), Built(3, 100), Built(4, 104)));   // A hole without the mod
            Assert.Equal(3, watch.Events.Count);
            Assert.Equal(104, watch.Events[2].Month);
        }

        [Fact]
        public void ANewLineIsNewsAndAFailedReadIsNot()
        {
            var watch = new EventWatch();
            watch.Look(Month(5) with { Lines = new[] { (1, 1) } });
            watch.Look(Month(6) with { Lines = null });
            watch.Look(Month(7) with { Lines = new[] { (1, 1), (4, 12) } });
            Assert.Equal(new CityEvent(7, CityEventKind.NewLine, 12), Assert.Single(watch.Events));
        }

        [Fact]
        public void ANewFerryLineIsNewsAndAFerryModThatIsAwayIsNot()
        {
            (string, int, string, CityAdvisor.src.Core.Transit.TransitMode)[] one = { ("mod:1", 1, "Old", CityAdvisor.src.Core.Transit.TransitMode.Ferry) };
            var watch = new EventWatch();
            watch.Look(Month(5));                                                       // No ferry mod
            watch.Look(Month(6) with { Ferries = one });                                // The mod arrives with its lines: only notes
            watch.Look(Month(7) with { Ferries = Array.Empty<(string, int, string, CityAdvisor.src.Core.Transit.TransitMode)>() });   // Not ready
            watch.Look(Month(8) with { Ferries = null });
            watch.Look(Month(9) with { Ferries = one.Append(("mod:2", 2, "North", CityAdvisor.src.Core.Transit.TransitMode.Ferry)).Append(("mod:3", 3, null, CityAdvisor.src.Core.Transit.TransitMode.Ferry)).ToArray() });
            Assert.Equal(new[] { new CityEvent(9, CityEventKind.NewFerry, 2, 0.0, "North"), new CityEvent(9, CityEventKind.NewFerry, 3) }, watch.Events);

            var empty = new EventWatch();
            empty.Look(Month(5) with { Ferries = Array.Empty<(string, int, string, CityAdvisor.src.Core.Transit.TransitMode)>() });
            empty.Look(Month(6) with { Ferries = one });
            Assert.Single(empty.Events);   // The first ferry line of the city
        }

        [Fact]
        public void EachMarkOfResidentsIsToldOnlyOnce()
        {
            var watch = new EventWatch();
            int month = 0;
            foreach (int residents in new[] { 900, 1_100, 900, 1_200, 12_000 })
            {
                watch.Look(Month(month++) with { Residents = residents });
            }
            Assert.Equal(new[] { (1, 1_000.0), (4, 10_000.0) }, watch.Events.Select(e => (e.Month, e.Value)));
        }

        [Fact]
        public void TheMoneyEventsNeedAChange()
        {
            var watch = new EventWatch();
            watch.Look(Month(0) with { Debt = 100.0, Flow = -5.0 });
            watch.Look(Month(1) with { Debt = 100.0, Flow = -5.0 });
            watch.Look(Month(2) with { Debt = 0.0, Flow = -5.0 });
            watch.Look(Month(3) with { Debt = 0.0, Flow = 5.0 });
            watch.Look(Month(4) with { Bankrupt = true });
            watch.Look(Month(5) with { Bankrupt = true });
            Assert.Equal(new[] { CityEventKind.DebtPaid, CityEventKind.BackInBlack, CityEventKind.Bankrupt }, watch.Events.Select(e => e.Kind));
        }

        [Fact]
        public void AHoleStartsAgainWithoutNews()
        {
            var watch = new EventWatch();
            watch.Look(Month(5, School(1)));
            watch.Look(Month(9, School(1), School(2)));
            Assert.Empty(watch.Events);
            watch.Look(Month(10, School(1), School(2), School(3)));
            Assert.Single(watch.Events);
        }

        [Fact]
        public void AnOlderMonthRemovesTheEventsThatDidNotHappenYet()
        {
            var watch = new EventWatch();
            watch.Look(Month(5));
            watch.Look(Month(6, School(1)));
            watch.Look(Month(7, School(1), School(2)));
            watch.Look(Month(7, School(1), School(2), School(3)));   // The same month again: nothing
            Assert.Equal(2, watch.Events.Count);
            watch.Look(Month(6, School(1)));
            Assert.Empty(watch.Events);
        }

        [Fact]
        public void OldEventsGoAway()
        {
            var watch = new EventWatch();
            watch.Look(Month(0));
            for (int m = 1; m < 60; m++)
            {
                watch.Look(Month(m, Enumerable.Range(0, m).Select(i => School(i)).ToArray()));
            }
            Assert.Equal(EventWatch.KeepMonths, watch.Events.Count);
        }

        // ---------- The edition ----------

        [Fact]
        public void AnEditionNeedsThreeScores()
        {
            var game = new GameYear { Scores = new Dictionary<YearTopic, double?[]> { [YearTopic.Education] = Line(50, 60), [YearTopic.Health] = Line(50, 60) } };
            Assert.Null(YearBuilder.Build(1, game, null, null, false));
            Assert.Null(YearBuilder.Build(1, null, null, null, false));
        }

        [Fact]
        public void ZeroUnemploymentOrDebtOrNaNIsNoData()
        {
            YearEdition e = Edition(Game((YearTopic.Unemployment, 0.0, 5.0), (YearTopic.Debt, 10.0, 0.0), (YearTopic.Education, double.NaN, 5.0)));
            Assert.Equal(new[] { YearTopic.CleanAir, YearTopic.Power, YearTopic.Water }, e.Values.Select(v => v.Topic));
        }

        [Fact]
        public void TheFirstYearCanStartInItsSecondMonth()
        {
            GameYear game = Game();
            foreach (double?[] score in game.Scores.Values)
            {
                score[0] = null;
            }
            Assert.NotNull(YearBuilder.Build(0, game, null, null, false));
            Assert.Null(YearBuilder.Build(1, game, null, null, false));
        }

        [Fact]
        public void AStarIsToldInTheMonthItWasWonNotInTheOneTheGameWroteIt()
        {
            GameYear game = Game() with { Stars = new int?[] { 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3 } };
            CityEvent star = Assert.Single(Edition(game).Events);
            Assert.Equal(new CityEvent((11 * 12) + 3, CityEventKind.Star, 0, 3.0), star);
            Assert.Empty(Edition(game with { Cheated = true }).Events);
        }

        [Theory]
        [InlineData(9, true)]
        [InlineData(10, false)]
        [InlineData(74, true)]
        [InlineData(99, true)]
        [InlineData(149, true)]
        public void TheCityHasItsAnniversaries(int year, bool told)
        {
            Assert.Equal(told, Edition(year: year).Events.Any(e => e.Kind == CityEventKind.Anniversary && e.Value == year + 1));
        }

        [Fact]
        public void ARecordMustBeatTheOldBestByOnePoint()
        {
            GameYear game = Game((YearTopic.Education, 60.0, 72.0));
            GameYear With(double best) => game with { BestBefore = new Dictionary<YearTopic, double> { [YearTopic.Education] = best } };
            Assert.Equal(new CityEvent(144, CityEventKind.Record, (int)YearTopic.Education, 72.0), Assert.Single(Edition(With(71.0)).Events));
            Assert.Empty(Edition(With(71.5)).Events);
        }

        [Fact]
        public void OnlyTheEventsOfTheYearAreInItsEdition()
        {
            CityEvent[] events = { new(132, CityEventKind.DebtPaid), new(133, CityEventKind.DebtPaid), new(144, CityEventKind.DebtPaid), new(145, CityEventKind.DebtPaid) };
            Assert.Equal(new[] { 133, 144 }, Edition(events: events).Events.Select(e => e.Month));
        }

        [Fact]
        public void WithoutSamplesThereIsNoMoneyAndNoResidents()
        {
            YearEdition e = Edition(samples: new List<CitySample>());
            Assert.Null(e.ResidentsStart);
            Paper paper = Texts().Write(e, "Porto");
            Assert.False(paper.HasResidents);
            Assert.DoesNotContain(paper.Rows, r => r.Name == "Residents");
            Assert.Equal("There is no full record of residents and money for this year.", paper.Note);
        }

        [Fact]
        public void TheArchiveKeepsTenYearsAndAsksForTheLastFullOne()
        {
            var archive = new YearArchive();
            Assert.Null(archive.Due(11));
            Assert.Equal(0, archive.Due(12));
            for (int y = 0; y < 14; y++)
            {
                archive.Add(new YearEdition { Year = y });
            }
            Assert.Equal(YearArchive.Max, archive.Editions.Count);
            Assert.Equal(13, archive.Latest.Year);
            Assert.Null(archive.Due((14 * 12) + 11));
            Assert.Equal(14, archive.Due(15 * 12));
        }

        // ---------- The front page ----------

        [Fact]
        public void TheHeadlineFollowsTheOrderOfTheRules()
        {
            var events = new List<CityEvent> { new(140, CityEventKind.FirstBuilding, 7) };
            Headline Now(List<CitySample> samples = null, bool bankrupt = false) => YearEditor.Plan(Edition(samples: samples, events: events, bankrupt: bankrupt)).Headline;
            CityEventKind? Kind(List<CitySample> samples = null) => YearEditor.Plan(Edition(samples: samples, events: events)).HeadEvent?.Kind;

            Assert.Equal(CityEventKind.FirstBuilding, Kind());
            Assert.Equal(Headline.MoreResidents, Now(Samples(11, 10_000, 12_000)));
            Assert.Equal(Headline.FewerResidents, Now(Samples(11, 10_000, 8_000)));
            events.Add(new CityEvent(141, CityEventKind.Residents, 0, 10_000));
            Assert.Equal(CityEventKind.Residents, Kind(Samples(11, 9_000, 12_000)));
            Assert.Equal(Headline.FewerResidents, Now(Samples(11, 10_000, 8_000)));
            Assert.Equal(Headline.Bankrupt, Now(bankrupt: true));
            events.Add(new CityEvent(142, CityEventKind.Star, 0, 3));
            Assert.Equal(CityEventKind.Star, Kind());
            events.Add(new CityEvent(144, CityEventKind.Anniversary, 0, 100));
            Assert.Equal(CityEventKind.Anniversary, Kind());
        }

        [Fact]
        public void AQuietYearAndAYearWithOneChange()
        {
            Assert.Equal(Headline.Quiet, YearEditor.Plan(Edition()).Headline);
            PaperPlan plan = YearEditor.Plan(Edition(Game((YearTopic.Education, 60, 72), (YearTopic.Health, 60, 54))));
            Assert.Equal(Headline.Item, plan.Headline);
            Assert.Equal(YearTopic.Education, plan.HeadItem.Value.Topic);
            Assert.Empty(plan.Good);   // The headline is not repeated
            Assert.Equal(YearTopic.Health, Assert.Single(plan.Bad).Value.Topic);
        }

        [Fact]
        public void LessUnemploymentIsGoodAndASmallChangeIsNotTold()
        {
            Assert.Equal(1, YearEditor.VerdictOf(new YearValue(YearTopic.Unemployment, 9, 5)));
            Assert.Equal(-1, YearEditor.VerdictOf(new YearValue(YearTopic.Debt, 10, 20)));
            Assert.Equal(-1, YearEditor.VerdictOf(new YearValue(YearTopic.Health, 60, 50)));
            Assert.Equal(1, YearEditor.VerdictOf(new YearValue(YearTopic.Health, 50, 60)));
            Assert.Equal(0, YearEditor.VerdictOf(new YearValue(YearTopic.Health, 50, 54.9)));
        }

        [Fact]
        public void AScoreAndItsServiceAreOneItem()
        {
            int health = (int)Category.Health;
            int[] Levels(int month)
            {
                var levels = new int[8];
                levels[health] = month > 5 ? 4 : 0;
                levels[(int)Category.Security] = month > 8 ? 3 : 0;
                return levels;
            }
            YearEdition e = Edition(Game((YearTopic.Health, 64, 47)), Samples(11, 10_000, 10_000, levels: Levels));
            PaperPlan plan = YearEditor.Plan(e);
            Assert.Equal(7, plan.HeadItem.BadChecks);
            Assert.True(plan.HeadItem.Critical);
            Assert.Equal(Category.Security, Assert.Single(plan.Bad).Service);
            Assert.Equal("The year ended with 10,000 residents, the same as at the start. From 64 to 47. Critical in 7 of 12 monthly checks.", Texts().Write(e, null).Lead);
        }

        [Fact]
        public void MonthsBelowZeroAreAConcern()
        {
            Paper paper = Texts().Write(Edition(Game((YearTopic.Education, 60, 90)), Samples(11, 10_000, 10_000, -50.0)), "Porto");
            Assert.Equal(new PaperLine("Balance in the red", "The balance was below zero in 12 of 12 months."), Assert.Single(paper.Bad));
        }

        [Fact]
        public void TheSameEventMoreThanOnceIsOneLineAndTheyAreInOrder()
        {
            CityEvent[] events =
            {
                new(134, CityEventKind.NewBuilding, 7), new(135, CityEventKind.Star, 0, 2), new(136, CityEventKind.NewBuilding, 7), new(137, CityEventKind.FirstBuilding, 7),
                new(138, CityEventKind.NewLine, 1204), new(139, CityEventKind.NewFerry, 2, 0.0, "North"), new(140, CityEventKind.NewFerry, 3),
            };
            Paper paper = Texts().Write(Edition(events: events), "Porto");
            Assert.Equal("Porto wins a star: 2 of 5", paper.Headline);
            Assert.Equal(new[] { "Month 2: School: 2 new buildings in the year.", "Month 5: First of its type in the city: School.", "Month 6: New bus line: 1204.",
                "Month 7: New ferry line: North.", "Month 8: New ferry line: 3." },
                paper.Events.Select(x => x.Title + ": " + x.Body));
        }

        [Fact]
        public void AtMostSixEvents()
        {
            Assert.Equal(YearEditor.MaxEvents, YearEditor.Plan(Edition(events: Enumerable.Range(0, 11).Select(i => new CityEvent(133 + i, CityEventKind.NewLine, i)))).Events.Count);
        }

        // ---------- The texts ----------

        private static IEnumerable<YearEdition> EveryKindOfYear()
        {
            CityEvent[] all = Enum.GetValues(typeof(CityEventKind)).Cast<CityEventKind>()
                .SelectMany(k => new[] { new CityEvent(135, k, 1, 3, k == CityEventKind.OtherMod ? "Gold medal" : null), new CityEvent(136, k, 1, 3, k == CityEventKind.OtherMod ? "Fire" : null) }).ToArray();
            foreach (CityEvent e in all)
            {
                yield return Edition(events: new[] { e, new CityEvent(134, CityEventKind.Star, 0, 2) });
                yield return Edition(events: new[] { e with { Value = 50_000 } });
                yield return Edition(events: all.Where(x => x.Kind == e.Kind));
            }
            foreach (YearTopic t in Enum.GetValues(typeof(YearTopic)))
            {
                yield return Edition(Game((t, 30, 60)));
                yield return Edition(Game((t, 60, 30)));
            }
            yield return Edition(samples: Samples(11, 1_000, 2_000, -1, _ => new[] { 4, 3, 4, 3, 4, 3, 4, 3 }));
            yield return Edition(samples: Samples(11, 2_000, 1_000));
            yield return Edition(bankrupt: true);
            yield return Edition(samples: new List<CitySample>());
        }

        [Fact]
        public void EveryPaperIsCompleteInEveryLanguage()
        {
            List<YearEdition> years = EveryKindOfYear().ToList();
            foreach (string language in LanguageCatalog.Languages)
            {
                PaperTexts texts = Texts(language);
                foreach (YearEdition year in years)
                {
                    foreach (string city in new[] { "Porto", null })
                    {
                        Paper p = texts.Write(year, city);
                        string all = string.Join("\n", new[] { p.Name, p.Headline, p.Note }.Concat(p.Events.Concat(p.Good).Concat(p.Bad).SelectMany(l => new[] { l.Title, l.Body }))
                            .Concat(p.Rows.SelectMany(r => new[] { r.Name, r.Start, r.End, r.Change })));
                        Assert.DoesNotContain("{", all + p.Lead);
                        Assert.DoesNotContain("cityadvisor.", all + p.Lead);
                        Assert.DoesNotContain("\n\n", all);
                    }
                }
            }
        }

        [Fact]
        public void TheNumbersFollowTheLanguage()
        {
            YearEdition e = Edition(Game((YearTopic.Unemployment, 6.24, 13.4), (YearTopic.Education, 61, 72)), Samples(11, 48_210, 57_663));
            PaperRow[] rows = Texts("Spanish").Write(e, "Porto").Rows.ToArray();
            Assert.Equal(new PaperRow("Habitantes", "48.210", "57.663", "+19,6%", 1), rows[0]);
            Assert.Equal(new PaperRow("Desempleo", "6,2%", "13,4%", "+7,2", -1), rows.Single(r => r.Name == "Desempleo"));
            Assert.Equal(new PaperRow("Educación", "61", "72", "+11", 1), rows.Single(r => r.Name == "Educación"));
        }

        // ---------- The save file ----------

        [Fact]
        public void TheFileKeepsThePaper()
        {
            var history = NewHistory();
            history.Watch.Look(Month(132, School(1)) with { Residents = 900, Lines = new[] { (4, 2) }, Ferries = new[] { ("mod:\"1\"", 1, "Old", CityAdvisor.src.Core.Transit.TransitMode.Ferry) } });
            history.Watch.Look(Month(133, School(1), School(2, 3)) with { Residents = 1_000, Debt = 5.0, Flow = -1.0, Lines = new[] { (4, 2) } });
            foreach (CitySample s in Samples(11, 10_000, 12_000, levels: _ => new[] { 0, 1, 2, 3, 4, 3, 0, 0 }))
            {
                history.Trends.Record(s);
            }
            CityEvent other = new(140, CityEventKind.OtherMod, 0, 3, "Gold \"medal\"");
            YearEdition edition = YearBuilder.Build(11, Game((YearTopic.Education, 60, 72)), history.Trends.Samples, history.Watch.Events.Append(other), true);
            edition.Read = true;
            history.Papers.Add(edition);

            string json = HistoryJson.Write(history.ToFile());
            var back = NewHistory();
            back.Restore(HistoryJson.Read(json));
            Assert.Equal(json, HistoryJson.Write(back.ToFile()));
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 3, 0, 0 }, back.Trends.Samples[3].Levels);
            Assert.True(back.Papers.Latest.Read);
            Assert.True(back.Papers.Latest.Bankrupt);
            Assert.Equal(edition.Events, back.Papers.Latest.Events);
            Assert.Equal(Texts().Write(edition, "Porto").Rows, Texts().Write(back.Papers.Latest, "Porto").Rows);
            back.Watch.Look(Month(134, School(1), School(2, 4)) with { Lines = new[] { (4, 2), (5, 3) }, Ferries = new[] { ("mod:\"1\"", 1, "Old", CityAdvisor.src.Core.Transit.TransitMode.Ferry), ("mod:2", 2, "North", CityAdvisor.src.Core.Transit.TransitMode.Ferry) } });
            Assert.Equal(new[] { CityEventKind.Expanded, CityEventKind.NewLine, CityEventKind.NewFerry }, back.Watch.Events.Where(e => e.Month == 134).Select(e => e.Kind));
        }

        [Fact]
        public void AFileOfAnOlderVersionStillOpensAndTheVersionDoesNotChange()
        {
            Assert.Equal(5, HistoryFile.CurrentVersion);   // A higher number would lock 2.3.0 out of the city
            string json = HistoryJson.Write(NewHistory().ToFile());
            Assert.DoesNotContain("papers", json);
            Assert.DoesNotContain("watch", json);
            HistoryFile file = HistoryJson.Read(json);
            Assert.Null(file.watch);
            Assert.Empty(file.papers);
        }

        [Fact]
        public void ADamagedPaperIsLeftOut()
        {
            var file = new HistoryFile();
            file.papers.Add(new HistoryPaper { year = 3 });
            file.papers.Add(new HistoryPaper { year = 4, problems = null });
            file.events.Add(new HistoryEvent { month = 3, kind = 999 });
            file.events.Add(new HistoryEvent { month = 3, kind = (int)CityEventKind.Record, subject = 99 });
            file.watch = new HistoryWatch { month = 3, buildings = new List<int> { 1, 2 } };
            var watch = new EventWatch();
            var papers = new YearArchive();
            YearlyFile.Restore(file, watch, papers);
            Assert.Empty(papers.Editions);
            Assert.Empty(watch.Events);
            Assert.Null(watch.Buildings);
        }

        [Fact]
        public void TheLevelsGoToTheSampleOfTheirMonth()
        {
            var trends = new CityTrendHistory();
            trends.Record(new CitySample(1, 0, 0, 0, 0) { Month = 8 });
            trends.SetLevels(9, new int[8]);
            Assert.Null(trends.Samples[0].Levels);
            trends.SetLevels(8, new int[8]);
            Assert.NotNull(trends.Samples[0].Levels);
        }

        // ---------- The events of other mods ----------

        [Fact]
        public void OtherModsCanTellTheirEvents()
        {
            IList<IDictionary<string, object>> Medals(int from, int to) => new List<IDictionary<string, object>>
            {
                new Dictionary<string, object> { ["month"] = 135, ["text"] = "<b>Gold</b>\nmedal", ["weight"] = 9 },
                new Dictionary<string, object> { ["month"] = 200, ["text"] = "Another year" },
                new Dictionary<string, object> { ["month"] = "135", ["text"] = "Wrong type" },
                new Dictionary<string, object> { ["month"] = 135 },
                null,
            };
            var log = new List<string>();
            var slot = new Dictionary<string, Func<int, int, IList<IDictionary<string, object>>>>
            {
                ["medals"] = Medals, ["broken"] = (a, b) => throw new InvalidOperationException("no"), ["empty"] = (a, b) => null,
            };
            List<CityEvent> events = OutsideEvents.Read(133, 144, _ => slot, log.Add);
            Assert.Equal(new CityEvent(135, CityEventKind.OtherMod, 0, 3, "bGold/b medal"), Assert.Single(events));
            Assert.Single(log);
            Assert.Empty(OutsideEvents.Read(133, 144, _ => "something else", log.Add));
            Assert.Empty(OutsideEvents.Read(133, 144, _ => null, log.Add));
            Assert.Equal(OutsideEvents.MaxText, OutsideEvents.Clean(new string('a', 500)).Length);
        }
    }
}
