using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class ResumeTests : IDisposable
    {
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private string Staging => Path.Combine(world.Backups, ".staging");

        private int StagingEntries()
        {
            return Directory.Exists(Staging) ? Directory.GetFileSystemEntries(Staging).Length : 0;
        }

        [Fact]
        public void Quit_during_a_job_and_a_restart_make_one_complete_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var first = world.NewCore();
            first.Start();
            first.Paused = true;
            first.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            first.Quit();

            var second = world.NewCore();
            second.Start();
            TestWorld.Idle(second);
            var backups = TestWorld.BackupsOf(second, "Alpha");
            Assert.Single(backups);
            var tree = TestWorld.Tree(slot);
            var copy = TestWorld.Tree(backups[0].Folder);
            copy.Remove(BackupFile.FileName);
            Assert.Equal("", TestWorld.DescribeDiff(tree, copy));
            Assert.Equal(0, StagingEntries());
        }

        [Fact]
        public void Restart_deletes_leftover_restore_and_delete_folders()
        {
            Directory.CreateDirectory(Path.Combine(Staging, "restore-abcdef12"));
            File.WriteAllText(Path.Combine(Staging, "restore-abcdef12", "x.txt"), "x");
            Directory.CreateDirectory(Path.Combine(Staging, "delete-abcdef12"));
            File.WriteAllText(Path.Combine(Staging, "delete-abcdef12", "y.txt"), "y");

            var core = world.NewCore();
            core.Start();
            TestWorld.Idle(core);
            Assert.False(Directory.Exists(Path.Combine(Staging, "restore-abcdef12")), "a restore folder left by a stop must be deleted");
            Assert.False(Directory.Exists(Path.Combine(Staging, "delete-abcdef12")), "a delete folder left by a stop must be deleted");
        }

        [Fact]
        public void Restart_deletes_a_staging_folder_without_a_snapshot()
        {
            Directory.CreateDirectory(Path.Combine(Staging, "junk1"));
            File.WriteAllText(Path.Combine(Staging, "junk1", "a.txt"), "a");

            var core = world.NewCore();
            core.Start();
            TestWorld.Idle(core);
            Assert.False(Directory.Exists(Path.Combine(Staging, "junk1")), "a staging folder without snapshot.txt must be deleted");
        }

        [Fact]
        public void A_staged_file_that_changed_drops_the_job_and_makes_no_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var first = world.NewCore();
            first.Start();
            first.Paused = true;
            first.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            first.Quit();

            string job = Directory.GetDirectories(Staging).Single(d => File.Exists(Path.Combine(d, "snapshot.txt")));
            string staged = Directory.GetFiles(Path.Combine(job, "slot"), "*", SearchOption.AllDirectories).First();
            File.Delete(staged);
            File.WriteAllBytes(staged, new byte[] { 1, 2, 3 });

            var second = world.NewCore();
            second.Start();
            TestWorld.Idle(second);
            Assert.Empty(world.BackupFolders("Alpha"));
            Assert.Equal(0, StagingEntries());
        }
    }
}
