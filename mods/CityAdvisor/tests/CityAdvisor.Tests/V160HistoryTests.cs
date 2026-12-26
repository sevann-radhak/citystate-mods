using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Results;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 §3.8: history.json is really written and read, and the player's history is never lost by the mod.</summary>
    public class V160HistoryTests
    {
        /// <summary>A save folder in memory. Each save of the game is a new, empty one.</summary>
        private sealed class Folder : IHistoryFolder
        {
            public readonly Dictionary<string, byte[]> Files = new();
            public Func<string, bool> FailWrite = _ => false;
            public bool FailRead;

            public Folder With(string name, string text)
            {
                Files[name] = Encoding.UTF8.GetBytes(text);
                return this;
            }

            public string Text(string name = HistoryVault.FileName) => Files.TryGetValue(name, out byte[] b) ? Encoding.UTF8.GetString(b) : null;
            public bool Exists(string name) => Files.ContainsKey(name);
            public byte[] Read(string name, bool wait) => FailRead ? throw new IOException("in use") : Files[name];

            public void Write(string name, byte[] data)
            {
                if (FailWrite(name))
                {
                    Files[name] = data.Take(5).ToArray();   // half a file
                    throw new IOException("disk full");
                }
                Files[name] = data;
            }

            public void Delete(string name) => Files.Remove(name);

            public IHistoryFolder Fallback { get; set; }
        }

        private static CityHistory New() => new(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());

        private static BuildingSnapshot School(float users) => new()
        {
            LotIndex = 7, Category = Category.Education, IsBuilt = true, IsOpen = true, Users = users, Capacity = 600.5f, X = 10.4f, Z = -20.6f,
        };

        private static CityState City(int population, double flow) => new()
        {
            Population = population,
            Overview = new CityOverview { Finance = new FinanceSnapshot { TaxRevenue = 1234.56, ServiceCosts = 1000.1, MonthlyCashFlow = flow, Balance = -5.5e6 } },
        };

        /// <summary>Three months of a city, a followed line with a card and a tax that waits.</summary>
        private static CityHistory Played()
        {
            CityHistory h = New();
            for (int month = 10; month <= 12; month++)
            {
                Assert.True(h.RecordMonth(month, new[] { School(300.25f + month) }, City(1000 * month, 0.1 + month)));
            }
            h.FollowUps.Open(FollowUpKind.BusLane, FollowUpKeys.Line(4, 12, 2000), 11, 28.123456789012345, 0);
            h.FollowUps.Measure(FollowUpKind.BusLane, FollowUpKeys.Line(4, 12, 2000), 34.5, false, 12);
            h.FollowUps.Dismiss(FollowUpKind.BusLane, FollowUpKeys.Line(4, 12, 2000));
            h.FollowUps.Open(FollowUpKind.Tax, "LowIncome", 12, -1500.75, 12);
            h.FollowUps.SeeStarGoal("LowIncome", 10);
            return h;
        }

        private static Folder SavedBy(HistoryVault vault, CityHistory h)
        {
            Folder folder = new();
            Assert.Equal(HistoryOutcome.Ok, vault.Save(folder, h).Outcome);
            return folder;
        }

        // ---------- the file ----------

        [Theory]
        [InlineData("es-ES")]
        [InlineData("tr-TR")]
        [InlineData("en-US")]
        public void ASavedHistoryLoadsTheSameInAnyCulture(string culture)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                CityHistory saved = Played();
                Folder folder = SavedBy(new HistoryVault(), saved);

                CityHistory loaded = New();
                Assert.Equal(HistoryOutcome.Ok, new HistoryVault().Load(folder, loaded).Outcome);

                Assert.Equal(12, loaded.LastMonth);
                Assert.Equal(saved.Trends.Samples, loaded.Trends.Samples);
                Assert.Equal(saved.FollowUps.Items, loaded.FollowUps.Items);
                Assert.Equal(new[] { 310.25f, 311.25f, 312.25f }, loaded.Usage.SamplesOf(7).Select(s => s.Users));
                Assert.Equal(600.5f, loaded.Usage.SamplesOf(7)[0].Capacity);
                Assert.Equal((10, -21), loaded.Usage.PositionOf(7));
                Assert.Equal(3, loaded.Networks.SamplesOf(Category.Energy).Count);
                Assert.Equal(HistoryJson.Write(saved.ToFile()), HistoryJson.Write(loaded.ToFile()));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Fact]
        public void TheFieldNamesAreTheOnesOfTheOldFile()
        {
            string text = HistoryJson.Write(Played().ToFile());
            Assert.StartsWith("{\"version\":5,\"lastMonth\":12,\"lots\":[{\"lot\":7,\"category\":0,\"hasPosition\":true,\"x\":10,\"z\":-21,\"samples\":[{\"users\":310.25,\"capacity\":600.5}", text);
            // 2.1.0 adds "month" after "balance" (old readers ignore it); the old names and values stay as they were.
            Assert.Contains("\"city\":[{\"population\":10000,\"tax\":1234.56,\"costs\":1000.1,\"flow\":10.1,\"balance\":-5500000,\"month\":10}", text);
            Assert.Contains("\"starGoal\":10}", text);
        }

        [Fact]
        public void TextIsEscaped()
        {
            const string key = "a\"b\\c\n\t\u0001ñ İ 😀";
            HistoryFile file = new();
            file.followUps.Add(new HistoryFollowUp { key = key });
            Assert.Equal(key, Assert.Single(HistoryJson.Read(HistoryJson.Write(file)).followUps).key);
        }

        [Fact]
        public void NotANumberIsNeverWritten()
        {
            CityHistory h = Played();
            h.Trends.Record(new CitySample(5, double.NaN, 1, double.PositiveInfinity, 1));
            Folder folder = SavedBy(new HistoryVault(), h);
            Assert.DoesNotContain("NaN", folder.Text());
            Assert.DoesNotContain("nfinity", folder.Text());
            Assert.DoesNotContain("∞", folder.Text());
            Assert.Equal(3, HistoryJson.Read(folder.Text()).city.Count);

            HistoryFile raw = new();
            raw.city.Add(new CityHistorySample { tax = double.NaN });
            Assert.Empty(HistoryJson.Read(HistoryJson.Write(raw)).city);   // the last guard: "null", and the reader drops the entry
        }

        // The file of every player of 1.5.0 or older.
        [Fact]
        public void TheOldFileOfThirteenBytesLoadsEmpty()
        {
            CityHistory h = New();
            HistoryVault vault = new();
            Assert.Equal(HistoryOutcome.Ok, vault.Load(new Folder().With(HistoryVault.FileName, "{\"version\":4}"), h).Outcome);
            Assert.Empty(h.Trends.Samples);
            Assert.Null(h.LastMonth);
            Assert.True(h.RecordMonth(50, new[] { School(1) }, City(1, 1)));
            Assert.Null(SavedBy(vault, h).Text(HistoryVault.BackupName));
        }

        [Fact]
        public void AFullVersionFourFileLoads()
        {
            const string text = "{\"version\":4,\"lots\":[{\"lot\":7,\"category\":0,\"hasPosition\":true,\"x\":1,\"z\":2,\"samples\":[{\"users\":1.5,\"capacity\":10.0}]}],"
                + "\"networks\":[{\"category\":3,\"samples\":[{\"users\":50.0,\"capacity\":90.0}]}],\"city\":[{\"population\":9,\"tax\":1.0,\"costs\":2.0,\"flow\":-1.0,\"balance\":4.0}]}";
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.Ok, new HistoryVault().Load(new Folder().With(HistoryVault.FileName, text), h).Outcome);
            Assert.Single(h.Usage.SamplesOf(7));
            Assert.Single(h.Networks.SamplesOf(Category.Energy));
            Assert.Single(h.Trends.Samples);
            Assert.Empty(h.FollowUps.Items);
        }

        [Fact]
        public void UnknownAndMissingFieldsAreNotDamage()
        {
            HistoryFile f = HistoryJson.Read("{\"new\":{\"a\":[1,null]},\"version\":5,\"city\":[{\"population\":1},7,null,{\"population\":1,\"tax\":1,\"costs\":1,\"flow\":1,\"balance\":1,\"extra\":\"x\"}],\"lots\":\"none\"}");
            Assert.Single(f.city);
            Assert.Empty(f.lots);
        }

        [Theory]
        [InlineData("{\"version\":5,\"city\":[{\"popu")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{}")]
        [InlineData("{\"version\":\"5\"}")]
        [InlineData("{\"version\":5} x")]
        [InlineData("{\"version\":5,\"a\":\"\\uZZZZ\"}")]
        [InlineData("\0\0\0\0")]
        public void DamagedTextNeverThrows(string text)
        {
            Assert.Null(HistoryJson.Read(text));
        }

        [Fact]
        public void AVeryDeepFileIsDamagedNotACrash()
        {
            Assert.Null(HistoryJson.Read(new string('[', 200000)));
            Assert.Null(HistoryJson.Read(string.Concat(Enumerable.Repeat("{\"a\":", 200000))));
        }

        [Fact]
        public void ValuesOutOfRangeAreLeftOut()
        {
            CityHistory h = New();
            const string text = "{\"version\":5,\"lots\":[{\"lot\":-1,\"category\":0,\"samples\":[{\"users\":1,\"capacity\":1}]},{\"lot\":1,\"category\":99,\"samples\":[{\"users\":1,\"capacity\":1}]},"
                + "{\"lot\":2,\"category\":0,\"samples\":[{\"users\":-1,\"capacity\":1}]},{\"lot\":1e40,\"category\":0,\"samples\":[]}],"
                + "\"city\":[{\"population\":-1,\"tax\":1,\"costs\":1,\"flow\":1,\"balance\":1},{\"population\":1,\"tax\":1e300,\"costs\":1,\"flow\":1,\"balance\":1}],"
                + "\"followUps\":[{\"kind\":9,\"key\":\"k\",\"startMonth\":1,\"before\":1,\"beforeAux\":0,\"after\":0,\"state\":0,\"readMonth\":0}]}";
            Assert.Equal(HistoryOutcome.Ok, new HistoryVault().Load(new Folder().With(HistoryVault.FileName, text), h).Outcome);
            Assert.Equal(0, h.Usage.Count);
            Assert.Empty(h.Trends.Samples);
            Assert.Empty(h.FollowUps.Items);
        }

        [Fact]
        public void AListLongerThanAnyCityIsLeftOut()
        {
            string many = string.Join(",", Enumerable.Repeat("{\"population\":1,\"tax\":1,\"costs\":1,\"flow\":1,\"balance\":1}", HistoryValidation.MaxListLength + 1));
            Assert.Empty(HistoryJson.Read("{\"version\":5,\"city\":[" + many + "]}").city);
        }

        // ---------- the saves of the game: a new, empty folder each time ----------

        [Fact]
        public void ADamagedFileIsKeptInEverySaveAfterIt()
        {
            HistoryVault vault = new();
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.Damaged, vault.Load(new Folder().With(HistoryVault.FileName, "{\"version\":5,\"ci"), h).Outcome);
            Assert.False(vault.Locked);

            Folder first = SavedBy(vault, h);
            Assert.Equal("{\"version\":5,\"ci", first.Text(HistoryVault.BackupName));
            Assert.NotNull(HistoryJson.Read(first.Text()));

            // The next session loads the good file and still carries the copy.
            HistoryVault next = new();
            Assert.Equal(HistoryOutcome.Ok, next.Load(first, h).Outcome);
            Assert.Equal("{\"version\":5,\"ci", SavedBy(next, h).Text(HistoryVault.BackupName));
        }

        [Fact]
        public void WithoutTheCopyNothingNewIsWritten()
        {
            HistoryVault vault = new();
            CityHistory h = New();
            vault.Load(new Folder().With(HistoryVault.FileName, "damaged"), h);
            Folder save = new() { FailWrite = name => name == HistoryVault.BackupName };
            Assert.Equal(HistoryOutcome.Failed, vault.Save(save, h).Outcome);
            Assert.Equal("damaged", save.Text());
        }

        [Fact]
        public void ANewerFileComesBackAsItWas()
        {
            const string text = "{ \"version\": 6, \"lots\": {\"other\": \"shape\"} }";
            HistoryVault vault = new();
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.Newer, vault.Load(new Folder().With(HistoryVault.FileName, text), h).Outcome);
            Assert.True(vault.Locked);
            for (int i = 0; i < 2; i++)
            {
                Folder save = new();
                Assert.Equal(HistoryOutcome.Newer, vault.Save(save, h).Outcome);
                Assert.Equal(text, save.Text());
            }
        }

        [Fact]
        public void AFailedWriteGivesBackTheLastGoodHistory()
        {
            HistoryVault vault = new();
            CityHistory h = New();
            string good = HistoryJson.Write(Played().ToFile());
            vault.Load(new Folder().With(HistoryVault.FileName, good), h);

            int writes = 0;
            Folder save = new() { FailWrite = _ => ++writes == 1 };
            HistoryReport report = vault.Save(save, h);
            Assert.Equal(HistoryOutcome.Failed, report.Outcome);
            Assert.Equal("disk full", report.Error);
            Assert.Equal(good, save.Text());

            Folder full = new() { FailWrite = _ => true };
            Assert.Equal(HistoryOutcome.Failed, vault.Save(full, h).Outcome);   // no exception
            Assert.Null(full.Text());                                           // and no half file
        }

        [Fact]
        public void AFileInUseIsNotReplacedByAnEmptyHistory()
        {
            string good = HistoryJson.Write(Played().ToFile());
            Folder source = new Folder().With(HistoryVault.FileName, good);
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.Unreadable, vault.Load(source, h).Outcome);
            Assert.True(vault.Locked);

            Folder save = new();
            Assert.Equal(HistoryOutcome.Unreadable, vault.Save(save, h).Outcome);
            Assert.Null(save.Text());

            source.FailRead = false;   // free again: the unknown file goes to the new save as it was
            Folder later = new();
            vault.Save(later, h);
            Assert.Equal(good, later.Text());
        }

        [Fact]
        public void TheNextCityGetsNothingOfTheOneBefore()
        {
            HistoryVault vault = new();
            CityHistory h = New();
            vault.Load(new Folder().With(HistoryVault.FileName, "damaged"), h);
            vault.Clear();
            h.Clear();
            Folder save = SavedBy(vault, h);
            Assert.False(save.Exists(HistoryVault.BackupName));

            vault.Load(new Folder().With(HistoryVault.FileName, HistoryJson.Write(Played().ToFile())), h);
            vault.Load(new Folder(), h);   // a city without history, straight after
            Assert.Empty(h.Trends.Samples);
            Assert.Empty(h.FollowUps.Items);
        }

        // ---------- the months after a load ----------

        [Fact]
        public void AMonthIsRecordedOnce()
        {
            CityHistory h = Played();
            Assert.False(h.RecordMonth(12, new[] { School(1) }, City(1, 1)));
            Assert.Equal(3, h.Trends.Samples.Count);
            Assert.True(h.RecordMonth(14, new[] { School(1) }, City(1, 1)));   // one month missed: still a trend
            Assert.Equal(4, h.Trends.Samples.Count);
        }

        [Theory]
        [InlineData(15)]   // the mod was off for months: the game kept its file
        [InlineData(5)]
        public void AHoleOrAMonthBeforeStartsOver(int month)
        {
            CityHistory h = Played();
            Assert.True(h.RecordMonth(month, new[] { School(1) }, City(1, 1)));
            Assert.Single(h.Trends.Samples);
            Assert.Single(h.Usage.SamplesOf(7));
            Assert.Single(h.Networks.SamplesOf(Category.Energy));
            Assert.False(h.Trends.Of(null).HasMoney);
            Assert.Equal(2, h.FollowUps.Items.Count);   // they have their own months
        }

        [Fact]
        public void TheTrendGoesOnAfterALoad()
        {
            CityHistory h = New();
            new HistoryVault().Load(SavedBy(new HistoryVault(), Played()), h);
            Assert.True(h.Trends.Of(null).HasMoney);
            h.RecordMonth(13, new[] { School(320) }, City(13000, 13.1));
            CityTrends trends = h.Trends.Of(null);
            Assert.Equal(3, trends.Span);
            Assert.Equal(3.0, trends.FlowChange.Value, 6);
        }

        [Fact]
        public void AFollowUpThatIsOverTakesNoLateReading()
        {
            ResultTracker tracker = new();
            tracker.Follow.Restore(5, new[]
            {
                new FollowUp(FollowUpKind.Tax, "LowIncome", 10, 1000, 12, 0, FollowUpState.Waiting),
                new FollowUp(FollowUpKind.Tax, "HighIncome", 90, 1000, 12, 0, FollowUpState.Waiting),   // of the future
            });
            tracker.Tick(40, 30, null, new[] { new TaxSample("LowIncome", 10, 9000, 10000), new TaxSample("HighIncome", 10, 9000, 10000) }, null);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ALoadedTaxIsReadWhenTheGameConfirmsTheBalance()
        {
            ResultTracker tracker = new();
            tracker.Follow.Restore(5, new[] { new FollowUp(FollowUpKind.Tax, "LowIncome", 10, 1000, 14, 0, FollowUpState.Waiting) { StarGoal = 10 } });
            tracker.Tick(13, 0, null, new[] { new TaxSample("LowIncome", 10, double.NaN, 10000) }, null);
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Items[0].State);
            tracker.Tick(14, 0, null, new[] { new TaxSample("LowIncome", 10, 300, 10000) }, null);
            ResultCard card = Assert.Single(tracker.Cards(14, new ResultContext(_ => "n", _ => null, 10000)));
            Assert.Equal(ResultKeys.TitlePlan, card.Title.Key);
        }

        // ---------- minor points of the review ----------

        [Fact]
        public void AServiceThatWasNotFullHasANeutralCardWhenItsUseGoesDown()
        {
            var f = new FollowUp(FollowUpKind.Service, "k", 1, 80, 0, 60, FollowUpState.Measured);
            ResultCard card = ResultAdvisor.Evaluate(f, new ResultInputs("n", 0, 5, 5, 1000, null, 0, false));
            Assert.Equal(ResultKeys.TitlePlan, card.Title.Key);
            Assert.Equal(ResultLevel.Info, card.Level);
            Assert.Null(card.Next);
        }
    }
}
