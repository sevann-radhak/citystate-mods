using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // Data safety: more edge cases of interrupted and repeated work.
    public sealed class SecondReviewTests : IDisposable
    {
        private const string City = "Alpha";
        private const long Reserve = 1024L * 1024 * 1024;
        private readonly TestWorld world = new TestWorld();

        public void Dispose()
        {
            SetAttributes(world.DataRoot, FileAttributes.Normal);
            world.Dispose();
        }

        private string Staging => Path.Combine(world.Backups, ".staging");

        private static List<ModEntry> NoMods() => new List<ModEntry>();

        private static long At(int hour, int minute) => TestWorld.Ticks(2026, 12, 22, hour, minute);

        private static BackupInfo Of(GuardCore core, long ticks) =>
            TestWorld.BackupsOf(core, City).FirstOrDefault(b => b.SaveTicks == ticks);

        private static void SetAttributes(string folder, FileAttributes value)
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, value);
        }

        private GuardCore Started()
        {
            var core = world.NewCore();
            core.Start();
            return core;
        }

        // ownBytes: data that no other backup has, so each backup needs space.
        private void Autosave(GuardCore core, long ticks, string city = City, int ownBytes = 0)
        {
            world.Utc = new DateTime(ticks, DateTimeKind.Utc);
            string slot = world.SlotDir(city, "autosave");
            world.Forget(slot);
            world.MakeSave(city, "autosave", ticks, true);
            if (ownBytes > 0)
            {
                var data = new byte[ownBytes];
                new Random((int)(ticks / TimeSpan.TicksPerSecond)).NextBytes(data);
                string path = Path.Combine(slot, "core", "buildings.csm");
                File.WriteAllBytes(path + ".tmp", data);
                File.Move(path + ".tmp", path, true);
            }
            core.Saved(slot, "1.2", NoMods(), 0, false);
        }

        private void AutosaveDone(GuardCore core, long ticks, string city = City, int ownBytes = 0)
        {
            Autosave(core, ticks, city, ownBytes);
            TestWorld.Idle(core);
        }

        // The next backup removes the oldest one, At(10, 0): only the newest of each hour stays.
        private GuardCore FiveBackups()
        {
            var core = Started();
            for (int i = 0; i < 5; i++) AutosaveDone(core, At(10, i * 5));
            TestWorld.Events(core);
            return core;
        }

        [Fact]
        public void Off_and_on_during_a_backup_ends_with_kept()
        {
            var core = FiveBackups();
            var old = Of(core, At(10, 0));
            core.SetKeep(old.Id, true);
            TestWorld.Idle(core);

            core.Paused = true;
            Autosave(core, At(10, 25));
            Thread.Sleep(150);                  // the first backup is in work
            core.SetKeep(old.Id, false);
            Autosave(core, At(10, 30));
            core.SetKeep(old.Id, true);
            core.Paused = false;
            TestWorld.Idle(core);

            Assert.True(Directory.Exists(old.Folder), "the backup that the player keeps was removed");
            Assert.True(Of(core, At(10, 0)).Keep);
        }

        // An antivirus reads a file of the old backup: the removal waits for up to 2 s.
        private void SaveWhileTheOldBackupIsInUse(GuardCore core, BackupInfo old, Action duringTheWait)
        {
            string file = Path.Combine(old.Folder, "core", "misc.csm");
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                Autosave(core, At(10, 25));
                var clock = Stopwatch.StartNew();
                while (world.BackupFolders(City).Length < 6) Assert.True(clock.Elapsed.TotalSeconds < 30, "no new backup");
                Thread.Sleep(300);
                duringTheWait();
            }
            TestWorld.Idle(core);
        }

        [Fact]
        public void Keep_during_the_removal_of_the_backup_saves_it()
        {
            var core = FiveBackups();
            var old = Of(core, At(10, 0));
            SaveWhileTheOldBackupIsInUse(core, old, () => core.SetKeep(old.Id, true));
            Assert.True(Directory.Exists(old.Folder), "the backup that the player keeps was removed");
            Assert.True(Of(core, At(10, 0)).Keep);
        }

        [Fact]
        public void Restore_during_the_removal_of_the_backup_works()
        {
            var core = FiveBackups();
            var old = Of(core, At(10, 0));
            bool started = false;
            SaveWhileTheOldBackupIsInUse(core, old, () => started = core.Restore(old.Id));
            Assert.True(started);
            var events = TestWorld.Events(core).Select(e => e.Type).ToList();
            Assert.Contains(GuardEventType.RestoreDone, events);
            Assert.DoesNotContain(GuardEventType.RestoreFailed, events);
        }

        // Stops the scan at one save until the test lets it go on.
        private sealed class SlowCodec : ISaveCodec
        {
            public ISaveCodec Inner;
            public long StopAt;
            public readonly ManualResetEventSlim Stopped = new ManualResetEventSlim(), Go = new ManualResetEventSlim();

            public bool TryRead(byte[] data, out SaveHead head)
            {
                bool ok = Inner.TryRead(data, out head);
                if (ok && StopAt != 0 && head.Ticks == StopAt)
                {
                    Stopped.Set();
                    Go.Wait(20000);
                }
                return ok;
            }

            public byte[] Rewrite(byte[] data, string saveName, long ticks) => Inner.Rewrite(data, saveName, ticks);
        }

        private static void CopyFolder(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(file, dest);
            }
        }

        [Fact]
        public void Keep_during_a_scan_of_the_folders_saves_the_backup()
        {
            var options = world.Options();
            var codec = new SlowCodec { Inner = world.Codec };
            options.Codec = codec;
            var core = new GuardCore(options);
            try
            {
                core.Start();
                for (int i = 0; i < 5; i++) AutosaveDone(core, At(10, i * 5));
                var old = Of(core, At(10, 0));

                // The player added a folder: the scan of the open window reads it.
                CopyFolder(world.MakeSave("Gift", "manual", At(1, 1)), Path.Combine(world.Backups, "Gift", "2026-12-22 01.01.00 Manual"));
                codec.StopAt = At(1, 1);
                core.Rescan();
                Assert.True(codec.Stopped.Wait(20000), "the scan did not read the new folder");
                Autosave(core, At(10, 25));
                core.SetKeep(old.Id, true);
                codec.Go.Set();
                TestWorld.Idle(core);
                Assert.True(Directory.Exists(old.Folder), "the backup that the player keeps was removed");
                Assert.True(Of(core, At(10, 0)).Keep);
            }
            finally
            {
                codec.Go.Set();
                core.Quit();
            }
        }

        // "ALPHA" is a new city of the player, Windows uses the folder "Alpha" for both.
        [Fact]
        public void The_letter_case_of_the_city_name_does_not_change_the_id_of_a_backup()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            AutosaveDone(core, At(11, 0), "ALPHA");
            string id = Of(core, At(11, 0)).Id;
            core.Rescan();
            TestWorld.Idle(core);
            Assert.Equal(id, Of(core, At(11, 0)).Id);
        }

        // The last autosave before the end of the game is always a waiting backup in the next session.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Marks_of_a_waiting_backup_survive_the_end_of_the_game(bool loads)
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            core.Paused = true;
            Autosave(core, At(9, 0));
            core.Quit();

            var second = world.NewCore();
            second.Paused = true;               // the game loads
            second.Start();
            second.Opening(world.SlotDir(City, "autosave"), "1.3", NoMods());
            second.Loaded(loads);
            second.Quit();                      // before the backup is ready

            var third = Started();
            TestWorld.Idle(third);
            var backup = Of(third, At(9, 0));
            Assert.Equal("1.3", backup.BeforeGame);
            Assert.True(loads ? backup.LoadedTicks > 0 : backup.FailedTicks > 0, "the result of the load is lost");
        }

        // The free space does not grow when backups go, for example because a download uses it.
        [Fact]
        public void Low_space_removes_only_what_is_missing()
        {
            var core = Started();
            for (int day = 1; day <= 20; day++) AutosaveDone(core, TestWorld.Ticks(2026, 12, day, 10, 0), City, 100000);
            int before = TestWorld.BackupsOf(core, City).Count;
            world.FreeBytes = Reserve + 1000;
            AutosaveDone(core, TestWorld.Ticks(2026, 12, 21, 10, 0), City, 100000);
            int after = TestWorld.BackupsOf(core, City).Count;
            Assert.True(after >= before - 2, "backups before: " + before + ", after: " + after);
        }

        [Fact]
        public void The_free_space_is_the_one_of_the_folder()
        {
            long expected = new DriveInfo(Path.GetPathRoot(world.DataRoot)).AvailableFreeSpace;
            Assert.InRange(FileOps.FreeSpace(world.DataRoot), expected - Reserve, expected + Reserve);
        }

        // The player protects a save in the Explorer. A hard link to a read-only file cannot be deleted.
        [Fact]
        public void Read_only_saves_leave_nothing_in_the_staging_folder()
        {
            string slot = world.MakeSave(City, "manual", At(9, 0));
            SetAttributes(slot, FileAttributes.ReadOnly);
            var core = Started();
            core.Opening(slot, "1.2", NoMods());
            core.Loaded(true);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, City));
            Assert.Empty(Directory.GetDirectories(Staging));
            Assert.True(new FileInfo(Path.Combine(slot, "saveInfo.csm")).IsReadOnly, "the save of the player lost its protection");
        }

        // The player protects a backup in the Explorer. The next backups are links to its files, so they are read-only too.
        [Fact]
        public void Read_only_backups_leave_nothing_in_the_staging_folder()
        {
            var core = FiveBackups();
            SetAttributes(Of(core, At(10, 20)).Folder, FileAttributes.ReadOnly);
            for (int i = 5; i < 8; i++) AutosaveDone(core, At(10, i * 5));
            Assert.Equal(5, TestWorld.BackupsOf(core, City).Count);
            Assert.Empty(Directory.GetDirectories(Staging));
        }

        // The files of the newest backup were read and linked before, so the mod trusts them.
        [Fact]
        public void A_backup_that_the_player_deleted_does_not_stop_the_next_one()
        {
            var core = Started();
            for (int i = 0; i < 3; i++) AutosaveDone(core, At(10, i * 5));
            foreach (string folder in world.BackupFolders(City)) Directory.Delete(folder, true);
            TestWorld.Events(core);
            AutosaveDone(core, At(10, 15));
            Assert.Equal(GuardEventType.BackupDone, TestWorld.Events(core).Single().Type);
            var copy = TestWorld.Tree(Of(core, At(10, 15)).Folder);
            copy.Remove(BackupFile.FileName);
            var save = TestWorld.Tree(world.SlotDir(City, "autosave"));
            foreach (string old in save.Keys.Where(k => k.Contains(".old")).ToList()) save.Remove(old);
            Assert.Equal("", TestWorld.DescribeDiff(save, copy));
        }

        [Fact]
        public void A_folder_that_windows_does_not_delete_does_not_delay_the_start()
        {
            for (int i = 0; i < 3; i++) Directory.CreateDirectory(Path.Combine(Staging, "delete-0000000" + i));
            string file = Path.Combine(Staging, "delete-00000000", "a.txt");
            using (new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var core = world.NewCore();
                var clock = Stopwatch.StartNew();
                core.Start();
                Assert.True(clock.ElapsedMilliseconds < 1000, "the start took " + clock.ElapsedMilliseconds + " ms");
                TestWorld.Idle(core);
            }
        }

        [Fact]
        public void A_restore_does_not_use_the_files_of_a_stopped_restore()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            TestWorld.Events(core);
            string id = Of(core, At(9, 0)).Id;
            string left = Path.Combine(Staging, "restore-" + id.Substring(0, 8));
            Directory.CreateDirectory(Path.Combine(left, "core"));
            File.WriteAllText(Path.Combine(left, "saveInfo.csm"), "half");
            File.WriteAllText(Path.Combine(left, "core", "extra.csm"), "half");
            core.Restore(id);
            TestWorld.Idle(core);
            var done = TestWorld.Events(core).Single();
            Assert.Equal(GuardEventType.RestoreDone, done.Type);
            Assert.False(File.Exists(Path.Combine(world.SlotDir(City, done.Detail), "core", "extra.csm")), "a file of the stopped restore is in the save");
        }

        [Fact]
        public void A_damaged_saveInfo_of_a_backup_is_found()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            TestWorld.Events(core);
            var backup = Of(core, At(9, 0));
            string info = Path.Combine(backup.Folder, "saveInfo.csm");
            File.WriteAllText(info, File.ReadAllText(info).Replace("population=1200", "population=9200"));
            core.Restore(backup.Id);
            TestWorld.Idle(core);
            var failed = TestWorld.Events(core).Single();
            Assert.Equal(GuardEventType.RestoreFailed, failed.Type);
            Assert.Equal("damaged", failed.Detail);
        }

        // The backup lost its data file and its saveInfo.csm is damaged: the date is not a date.
        [Theory]
        [InlineData("-5")]
        [InlineData("9223372036854775807")]
        public void A_backup_with_an_impossible_date_does_not_stop_the_clean_up(string ticks)
        {
            var first = Started();
            AutosaveDone(first, At(9, 0));
            string folder = Of(first, At(9, 0)).Folder;
            first.Quit();
            File.Delete(Path.Combine(folder, BackupFile.FileName));
            string info = Path.Combine(folder, "saveInfo.csm");
            File.WriteAllText(info, File.ReadAllText(info).Replace("ticks=" + At(9, 0), "ticks=" + ticks));

            var options = world.Options();
            options.ToLocal = null;             // the time of Windows, like in the game
            var core = new GuardCore(options);
            try
            {
                core.Start();
                for (int i = 0; i < 8; i++) AutosaveDone(core, At(10, i * 5));
                Assert.Equal(5, TestWorld.BackupsOf(core, City).Count);
                Assert.True(Directory.Exists(folder), "a folder that the mod cannot read must stay");
            }
            finally
            {
                core.Quit();
            }
        }
    }
}
