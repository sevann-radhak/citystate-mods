using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class ConcurrencyTests : IDisposable
    {
        private const int Rounds = 200;
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        [Fact]
        public void Game_saves_200_times_while_the_worker_runs_and_every_backup_equals_one_save()
        {
            var core = world.NewCore();
            core.Start();
            var sim = world.Game("Alpha");
            var versions = new Dictionary<long, Dictionary<string, string>>();
            var mods = new List<ModEntry>();

            for (int round = 0; round < Rounds; round++)
            {
                long ticks = T1 + round * TimeSpan.TicksPerSecond;
                var spec = new SaveSpec { City = "Alpha", Name = "Test city", Ticks = ticks, Auto = true, Revision = round };
                string slot = sim.Autosave(spec);
                versions[ticks] = TestWorld.Tree(slot);
                core.Saved(slot, "1.2", mods, 0, false);
            }
            TestWorld.Idle(core);

            Assert.False(TestWorld.Events(core).Any(e => e.Type == GuardEventType.BackupFailed),
                "no backup may fail while the game saves");
            var backups = TestWorld.BackupsOf(core, "Alpha");
            Assert.NotEmpty(backups);
            foreach (var b in backups)
            {
                Assert.True(versions.ContainsKey(b.SaveTicks), "a backup has ticks of no save: " + b.SaveTicks);
                var expected = versions[b.SaveTicks];
                var fromList = b.Files.ToDictionary(f => f.Path, f => f.Hash, StringComparer.Ordinal);
                string listDiff = TestWorld.DescribeDiff(expected, fromList);
                Assert.True(listDiff.Length == 0, "the file list of the backup at " + b.SaveTicks + " mixes two saves: " + listDiff);

                var onDisk = TestWorld.Tree(b.Folder);
                onDisk.Remove(BackupFile.FileName);
                string diskDiff = TestWorld.DescribeDiff(expected, onDisk);
                Assert.True(diskDiff.Length == 0, "the folder of the backup at " + b.SaveTicks + " mixes two saves: " + diskDiff);
            }
        }
    }
}
