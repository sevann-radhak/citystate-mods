using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.History;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 A1 and A2: a history that was in use at the load is read again, and a transit line whose read failed keeps its last route.</summary>
    public class V170RecoveryTests
    {
        /// <summary>A save folder in memory, with a fallback folder (autosave_previous) and a switch that makes the reads fail.</summary>
        private sealed class Folder : IHistoryFolder
        {
            public readonly Dictionary<string, byte[]> Files = new();
            public bool FailRead;
            public int WaitedReads;   // Reads asked to wait (R5)
            public int Reads;

            public Folder With(string name, string text)
            {
                Files[name] = Encoding.UTF8.GetBytes(text);
                return this;
            }

            public string Text(string name = HistoryVault.FileName) => Files.TryGetValue(name, out byte[] b) ? Encoding.UTF8.GetString(b) : null;
            public bool Exists(string name) => Files.ContainsKey(name);

            public byte[] Read(string name, bool wait)
            {
                Reads++;
                if (wait)
                {
                    WaitedReads++;
                }
                return FailRead ? throw new System.IO.IOException("in use") : Files[name];
            }

            public void Write(string name, byte[] data) => Files[name] = data;
            public void Delete(string name) => Files.Remove(name);
            public IHistoryFolder Fallback { get; set; }
        }

        private static CityHistory New() => new(new UsageHistory(), new CityTrendHistory(), new NetworkHistory(), new FollowUpTracker());

        private static string Good() => HistoryJson.Write(new HistoryFile { version = HistoryFile.CurrentVersion });

        [Fact]
        public void TheFileIsReadAgainWhenItIsFree()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.Unreadable, vault.Load(source, h).Outcome);
            Assert.True(vault.Reading);

            source.FailRead = false;
            Assert.Equal(HistoryOutcome.Ok, vault.Retry(h).Outcome);
            Assert.False(vault.Reading);
            Assert.False(vault.Locked);
        }

        [Fact]
        public void TheFileIsReadFromTheFallbackWhenItWasMoved()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);

            source.Files.Clear();   // The game rotated the save: the file is in autosave_previous now
            source.Fallback = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = false;
            Assert.Equal(HistoryOutcome.Ok, vault.Retry(h).Outcome);
            Assert.False(vault.Locked);
        }

        [Fact]
        public void TheLoadNeverTakesTheFallbackOfAnotherCity()
        {
            // R4: autosave_previous may hold the file of another city. A load reads its own save only.
            Folder source = new();
            source.Fallback = new Folder().With(HistoryVault.FileName, Good());
            HistoryVault vault = new();
            CityHistory h = New();
            Assert.Equal(HistoryOutcome.None, vault.Load(source, h).Outcome);
            Assert.False(vault.Reading);
            Assert.False(vault.Locked);
        }

        [Fact]
        public void AFileThatStaysInUseIsNeverReplacedAndSaveNeverThrows()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);

            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(HistoryOutcome.Unreadable, vault.Retry(h).Outcome);
            }
            Folder save = new();
            Assert.Equal(HistoryOutcome.Unreadable, vault.Save(save, h).Outcome);   // no exception
            Assert.Null(save.Text());
            Assert.True(vault.Reading);
        }

        [Fact]
        public void WhenNeitherPlaceHasTheFileTheHistoryStartsNew()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);

            source.Files.Clear();
            source.FailRead = false;
            Assert.Equal(HistoryOutcome.None, vault.Retry(h).Outcome);
            Assert.False(vault.Reading);
            Assert.False(vault.Locked);
        }

        [Fact]
        public void ARetryNeverWaits()
        {
            // R5: the load may wait for a file in use; a retry is one read with no wait.
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);
            Assert.True(source.WaitedReads > 0);

            int waitedAtLoad = source.WaitedReads;
            source.FailRead = false;
            _ = vault.Retry(h);
            Assert.Equal(waitedAtLoad, source.WaitedReads);
        }

        [Fact]
        public void AFileDamagedOnTheSecondTryIsKeptAsABackup()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);

            source.Files[HistoryVault.FileName] = Encoding.UTF8.GetBytes("not a history");
            source.FailRead = false;
            Assert.Equal(HistoryOutcome.Damaged, vault.Retry(h).Outcome);

            Folder later = new();
            _ = vault.Save(later, h);
            Assert.Equal("not a history", later.Text(HistoryVault.BackupName));
        }

        [Fact]
        public void AFileOfANewerVersionFoundOnTheSecondTryIsWrittenBackAsItWas()
        {
            Folder source = new Folder().With(HistoryVault.FileName, Good());
            source.FailRead = true;
            HistoryVault vault = new();
            CityHistory h = New();
            _ = vault.Load(source, h);

            string newer = HistoryJson.Write(new HistoryFile { version = HistoryFile.CurrentVersion + 1 });
            source.Files[HistoryVault.FileName] = Encoding.UTF8.GetBytes(newer);
            source.FailRead = false;
            Assert.Equal(HistoryOutcome.Newer, vault.Retry(h).Outcome);
            Assert.True(vault.Locked);

            Folder later = new();
            _ = vault.Save(later, h);
            Assert.Equal(newer, later.Text());
        }
    }

    /// <summary>1.7.0 A2: the lines of a transit read that failed keep their route of the last analysis, for 3 analyses in a row.</summary>
    public class V170TransitFallbackTests
    {
        private static TransitLine Line(int id) => new() { Id = id, Mode = TransitMode.Bus, Number = id };

        private static List<int> Ids(IEnumerable<TransitLine> lines) => lines.Select(l => l.Id).OrderBy(i => i).ToList();

        [Fact]
        public void OneFailedLineKeepsItsOldRouteAndTheScanIsUnread()
        {
            TransitFallback fallback = new();
            List<TransitLine> previous = new() { Line(1), Line(2), Line(3) };
            var result = fallback.Merge(new[] { Line(2), Line(3) }, new[] { 1 }, previous, false, out bool unread);
            Assert.True(unread);
            Assert.Equal(new[] { 1, 2, 3 }, Ids(result));
        }

        [Fact]
        public void AWholeSourceThatFailsKeepsAllItsOldLines()
        {
            TransitFallback fallback = new();
            List<TransitLine> previous = new() { Line(1), Line(2) };
            var result = fallback.Merge(Array.Empty<TransitLine>(), new[] { 1, 2 }, previous, true, out bool unread);
            Assert.True(unread);
            Assert.Equal(new[] { 1, 2 }, Ids(result));
        }

        [Fact]
        public void ThreeFailuresInARowDropTheOldLine()
        {
            TransitFallback fallback = new();
            IReadOnlyList<TransitLine> previous = new[] { Line(1), Line(2) };
            IReadOnlyList<TransitLine> first = fallback.Merge(new[] { Line(2) }, new[] { 1 }, previous, false, out _);
            Assert.Equal(new[] { 1, 2 }, Ids(first));

            IReadOnlyList<TransitLine> second = fallback.Merge(new[] { Line(2) }, new[] { 1 }, first, false, out _);
            Assert.Equal(new[] { 1, 2 }, Ids(second));

            IReadOnlyList<TransitLine> third = fallback.Merge(new[] { Line(2) }, new[] { 1 }, second, false, out _);
            Assert.Equal(new[] { 2 }, Ids(third));

            IReadOnlyList<TransitLine> fourth = fallback.Merge(new[] { Line(2) }, new[] { 1 }, third, false, out _);
            Assert.Equal(new[] { 2 }, Ids(fourth));   // dropped: not kept again from the analysis before
        }

        [Fact]
        public void AWholeSourceFailingFourTimesStaysUnread()
        {
            // R1: the follow-ups of the bus must not close while the source fails. Its lines are not read at all.
            TransitFallback fallback = new();
            IReadOnlyList<TransitLine> previous = new[] { Line(1), Line(2) };
            for (int i = 0; i < 4; i++)
            {
                IReadOnlyList<TransitLine> result = fallback.Merge(Array.Empty<TransitLine>(), new[] { 1, 2 }, previous, true, out bool unread);
                Assert.True(unread, "analysis " + (i + 1));
                previous = result;
            }
        }

        [Fact]
        public void AWholeSourceFailingWithNoPreviousLinesIsUnread()
        {
            // R1: the first analysis of a city, when the source fails: nothing to keep, and still not a read.
            TransitFallback fallback = new();
            var result = fallback.Merge(Array.Empty<TransitLine>(), Array.Empty<int>(), Array.Empty<TransitLine>(), true, out bool unread);
            Assert.True(unread);
            Assert.Empty(result);
        }

        [Fact]
        public void ALineDeletedFromTheGameIsGoneAtOnce()
        {
            TransitFallback fallback = new();
            List<TransitLine> previous = new() { Line(1), Line(2) };
            var result = fallback.Merge(new[] { Line(2) }, Array.Empty<int>(), previous, false, out bool unread);
            Assert.False(unread);
            Assert.Equal(new[] { 2 }, Ids(result));
        }

        [Fact]
        public void AScanWithoutFailuresIsNotUnread()
        {
            TransitFallback fallback = new();
            var result = fallback.Merge(new[] { Line(1) }, Array.Empty<int>(), new[] { Line(1) }, false, out bool unread);
            Assert.False(unread);
            Assert.Equal(new[] { 1 }, Ids(result));
        }
    }
}
