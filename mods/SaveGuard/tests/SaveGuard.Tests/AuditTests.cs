using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // Data safety: faults on disk, interrupted work and damaged files.
    public sealed class AuditTests : IDisposable
    {
        private const string City = "Alpha";
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static List<ModEntry> NoMods() => new List<ModEntry>();

        private static long At(int hour, int minute, int second = 0) => TestWorld.Ticks(2026, 12, 22, hour, minute, second);

        private GuardCore Started()
        {
            var core = world.NewCore();
            core.Start();
            return core;
        }

        // The game replaces the autosave slot and tells the mod. Without ownBytes all saves have the same files, except saveInfo.csm.
        private void Autosave(GuardCore core, long ticks, int ownBytes = 0)
        {
            world.Utc = new DateTime(ticks, DateTimeKind.Utc);
            string dir = world.SlotDir(City, "autosave");
            world.Forget(dir);
            world.MakeSave(City, "autosave", ticks, true);
            if (ownBytes > 0)
            {
                var data = new byte[ownBytes];
                new Random((int)(ticks / TimeSpan.TicksPerSecond)).NextBytes(data);
                string path = Path.Combine(dir, "core", "buildings.csm");
                File.WriteAllBytes(path + ".tmp", data);
                File.Move(path + ".tmp", path, true);
            }
            core.Saved(dir, "1.2", NoMods(), 0, false);
        }

        private void AutosaveDone(GuardCore core, long ticks, int ownBytes = 0)
        {
            Autosave(core, ticks, ownBytes);
            TestWorld.Idle(core);
        }

        // Five backups in one clock hour: the sixth one makes the oldest go.
        private GuardCore FiveBackups()
        {
            var core = Started();
            for (int i = 0; i < 5; i++) AutosaveDone(core, At(10, i * 5));
            TestWorld.Events(core);
            return core;
        }

        private static BackupInfo Of(GuardCore core, long ticks) =>
            TestWorld.BackupsOf(core, City).FirstOrDefault(b => b.SaveTicks == ticks);

        private long TicksOf(string slot)
        {
            Assert.True(world.Codec.TryRead(File.ReadAllBytes(Path.Combine(slot, "saveInfo.csm")), out SaveHead head));
            return head.Ticks;
        }

        private string RestoredSlot() => Directory.GetDirectories(world.CityDir(City), "Backup *").Single();

        private static void CopyFolder(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(file, dest);
            }
        }

        private static void RestoreWorks(GuardCore core, string id)
        {
            TestWorld.Events(core);
            Assert.True(core.Restore(id));
            TestWorld.Idle(core);
            Assert.Contains(TestWorld.Events(core), e => e.Type == GuardEventType.RestoreDone);
        }

        [Fact]
        public void A_save_that_ends_during_a_restore_is_older_than_the_restored_save()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            AutosaveDone(core, At(9, 30));
            core.Paused = true;                                      // the game saves
            world.Utc = new DateTime(At(9, 40), DateTimeKind.Utc);
            Assert.True(core.Restore(Of(core, At(9, 0)).Id));
            Autosave(core, At(9, 40, 5));                            // the game writes the date at the end of its save
            world.Utc = new DateTime(At(9, 40, 6), DateTimeKind.Utc);
            core.Paused = false;
            TestWorld.Idle(core);
            long restored = TicksOf(RestoredSlot());
            Assert.True(restored > At(9, 40, 5), "the game selects the newest save in its Load list");
            Assert.Contains(restored, Of(core, At(9, 0)).RestoredTicks);
        }

        // The restore of the first save ends while the backup of 10:12 still waits for the worker.
        private GuardCore RestoredWhileTheNewestBackupWaits()
        {
            var core = Started();
            AutosaveDone(core, At(10, 0));
            AutosaveDone(core, At(10, 10));
            core.Paused = true;
            Autosave(core, At(10, 11));
            System.Threading.Thread.Sleep(150);                      // this backup is in work
            Autosave(core, At(10, 12));                              // this one waits, and a restore goes before it
            Assert.True(core.Restore(Of(core, At(10, 0)).Id));
            TestWorld.Events(core);
            world.ClockRead = () => core.Paused = true;              // the last step of the restore, after its last pause
            core.Paused = false;
            var clock = Stopwatch.StartNew();
            while (!core.TryTakeEvent(out GuardEvent e) || e.Type != GuardEventType.RestoreDone)
                Assert.True(clock.Elapsed.TotalSeconds < 60, "no RestoreDone");
            world.ClockRead = null;
            Assert.Null(Of(core, At(10, 12)));
            return core;
        }

        private static void OnlyTheLastSaveHasTheMark(GuardCore core)
        {
            TestWorld.Idle(core);
            Assert.Equal("restore", Of(core, At(10, 12)).Replaced);
            Assert.Equal("", Of(core, At(10, 11)).Replaced);
            Assert.Equal("", Of(core, At(10, 10)).Replaced);
        }

        [Fact]
        public void The_last_save_before_a_restore_gets_the_mark_also_when_its_backup_waits()
        {
            var core = RestoredWhileTheNewestBackupWaits();
            core.Paused = false;
            OnlyTheLastSaveHasTheMark(core);
        }

        [Fact]
        public void The_mark_of_a_waiting_backup_survives_the_end_of_the_game()
        {
            RestoredWhileTheNewestBackupWaits().Quit();
            OnlyTheLastSaveHasTheMark(Started());
        }

        [Fact]
        public void A_backup_copied_into_Saves_by_hand_can_be_saved_and_restored_again()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            string hand = world.SlotDir(City, "by hand");
            CopyFolder(Of(core, At(9, 0)).Folder, hand);
            Assert.True(File.Exists(Path.Combine(hand, BackupFile.FileName)));

            // The player plays it and saves over it.
            world.MakeSave(City, "by hand", At(11, 0));
            core.Saved(hand, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            var second = Of(core, At(11, 0));
            Assert.DoesNotContain(second.Files, f => f.Path == BackupFile.FileName);
            RestoreWorks(core, second.Id);
            Assert.False(File.Exists(Path.Combine(RestoredSlot(), BackupFile.FileName)));
        }

        [Fact]
        public void A_list_that_already_has_the_data_file_can_be_restored()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            var backup = Of(core, At(9, 0));
            core.Quit();
            string data = Path.Combine(backup.Folder, BackupFile.FileName);
            Assert.True(BackupFile.TryRead(data, out BackupInfo info));
            info.Files.Add(new FileEntry { Path = BackupFile.FileName, Hash = new string('0', 64), Size = 10, Time = 10 });
            BackupFile.Write(data, info);

            var next = Started();
            RestoreWorks(next, backup.Id);
        }

        [Fact]
        public void Low_space_removes_old_backups_so_the_newest_save_always_has_one()
        {
            // About 5 saves fit above the reserve of 1 GB. The limit of the player (5 GB) is far away.
            world.FreeNow = () => Reserve + 5 * Save + Save / 2 - UsedByBackups();
            var core = Started();
            AutosaveDone(core, At(6, 0), Save);
            core.SetKeep(Of(core, At(6, 0)).Id, true);
            for (int i = 1; i < 16; i++)
            {
                AutosaveDone(core, At(6 + i, 0), Save);
                Assert.NotNull(Of(core, At(6 + i, 0)));              // the newest save always has a backup
                Assert.DoesNotContain(TestWorld.Events(core), e => e.Type == GuardEventType.LowSpace);
            }
            Assert.NotNull(Of(core, At(6, 0)));                      // kept by the player
            Assert.Equal(4, TestWorld.BackupsOf(core, City).Count);
        }

        [Fact]
        public void Another_program_fills_the_disk_and_one_save_later_the_backups_continue()
        {
            var core = Started();
            for (int i = 0; i < 6; i++) AutosaveDone(core, At(8 + i, 0), Save);
            TestWorld.Events(core);
            long before = UsedByBackups();
            world.FreeNow = () => Reserve + before - UsedByBackups();   // nothing is free above the reserve

            AutosaveDone(core, At(14, 0), Save);
            Assert.Contains(TestWorld.Events(core), e => e.Type == GuardEventType.LowSpace);
            Assert.Null(Of(core, At(14, 0)));
            Assert.Null(Of(core, At(8, 0)));                         // the oldest one makes the space
            AutosaveDone(core, At(15, 0), Save);
            Assert.NotNull(Of(core, At(15, 0)));
            Assert.True(world.FreeNow() >= Reserve + Save, "one more save must fit");
        }

        [Fact]
        public void Old_backups_that_are_too_small_to_help_stay()
        {
            var core = Started();
            for (int i = 0; i < 6; i++) AutosaveDone(core, At(8 + i, 0), Save);
            TestWorld.Events(core);
            world.FreeBytes = Reserve - 100L * Save;
            AutosaveDone(core, At(14, 0), Save);
            Assert.Contains(TestWorld.Events(core), e => e.Type == GuardEventType.LowSpace);
            Assert.Equal(6, TestWorld.BackupsOf(core, City).Count);
        }

        private const long Reserve = 1024L * 1024 * 1024;
        private const int Save = 100000;

        // Only the big file of each save. The small ones are shared by all backups.
        private long UsedByBackups() => TestWorld.Sizes(world.BackupFolders(City), Path.Combine("core", "buildings.csm"));

        [Fact]
        public void Keep_counts_at_once_while_another_backup_is_in_work()
        {
            var core = FiveBackups();
            var oldest = Of(core, At(10, 0));
            core.Paused = true;
            Autosave(core, At(10, 25));
            core.SetKeep(oldest.Id, true);
            Assert.True(Of(core, At(10, 0)).Keep, "the window shows it at once");
            core.Paused = false;
            TestWorld.Idle(core);
            Assert.True(Directory.Exists(oldest.Folder));
            Assert.True(Of(core, At(10, 0)).Keep);
            core.Quit();
            Assert.True(Of(StartedAndIdle(), At(10, 0)).Keep, "it is also in the data file");
        }

        private GuardCore StartedAndIdle()
        {
            var core = Started();
            TestWorld.Idle(core);
            return core;
        }

        [Fact]
        public void A_backup_that_waits_for_its_restore_is_not_removed()
        {
            var core = FiveBackups();
            var oldest = Of(core, At(10, 0));
            core.Paused = true;
            Autosave(core, At(10, 25));
            System.Threading.Thread.Sleep(150);                      // the new backup is in work
            Assert.True(core.Restore(oldest.Id));
            core.Paused = false;
            TestWorld.Idle(core);
            var events = TestWorld.Events(core);
            Assert.Contains(events, e => e.Type == GuardEventType.RestoreDone);
            Assert.DoesNotContain(events, e => e.Type == GuardEventType.RestoreFailed);
        }

        [Theory]
        [InlineData(@"..\..\..")]
        [InlineData("../../..")]
        [InlineData("1234567")]
        [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
        [InlineData("0123456789abcdef0123456789abcdef0")]
        public void A_data_file_with_another_form_of_id_is_not_trusted(string id)
        {
            var core = Started();
            for (int i = 0; i < 3; i++) AutosaveDone(core, At(8 + i, 0));
            string foreign = Path.Combine(world.Backups, "Gift", "2026-12-22 08.00.00 Manual");
            CopyFolder(Of(core, At(8, 0)).Folder, foreign);
            string data = Path.Combine(foreign, BackupFile.FileName);
            File.WriteAllLines(data, File.ReadAllLines(data).Select(l => l.StartsWith("id=") ? "id=" + id : l));
            core.Rescan();
            TestWorld.Idle(core);

            var gift = TestWorld.BackupsOf(core, "Gift").Single();
            Assert.False(gift.HasData);
            RestoreWorks(core, gift.Id);
            Assert.Equal(3, world.BackupFolders(City).Length);
            Assert.Single(world.BackupFolders("Gift"));
        }

        [Theory]
        [InlineData(-1L)]
        [InlineData(long.MaxValue)]
        public void A_date_that_does_not_exist_is_not_trusted(long ticks)
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            string path = Path.Combine(Of(core, At(8, 0)).Folder, BackupFile.FileName);
            Assert.True(BackupFile.TryRead(path, out BackupInfo info));
            info.SaveTicks = ticks;
            BackupFile.Write(path, info);
            Assert.False(BackupFile.TryRead(path, out info));
        }

        [Fact]
        public void Folders_that_the_player_removed_leave_the_list_without_a_wait()
        {
            var core = Started();
            for (int i = 0; i < 8; i++) AutosaveDone(core, At(6 + i, 0));
            core.LimitBytes = core.View.TotalSize;                   // the next backup is over the limit
            var removed = new[] { At(6, 0), At(7, 0), At(8, 0) };
            foreach (long ticks in removed) Directory.Delete(Of(core, ticks).Folder, true);

            var clock = Stopwatch.StartNew();
            AutosaveDone(core, At(14, 0));
            Assert.True(clock.Elapsed.TotalSeconds < 1.8, "each missing folder made the worker wait 2 s: " + clock.Elapsed);
            var left = TestWorld.BackupsOf(core, City).Select(b => b.SaveTicks).ToList();
            Assert.DoesNotContain(At(6, 0), left);
            Assert.Contains(At(9, 0), left);
            Assert.Contains(At(14, 0), left);
        }

        [Fact]
        public void A_backup_without_data_file_and_without_a_core_file_is_damaged()
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            var backup = Of(core, At(8, 0));
            core.Quit();
            File.Delete(Path.Combine(backup.Folder, BackupFile.FileName));
            File.Delete(Path.Combine(backup.Folder, "core", "roads.csm"));

            var next = Started();
            var info = TestWorld.BackupsOf(next, City).Single();
            Assert.False(info.HasData);
            Assert.True(next.Restore(info.Id));
            TestWorld.Idle(next);
            Assert.Contains(TestWorld.Events(next), e => e.Type == GuardEventType.RestoreFailed && e.Detail == "damaged");
            Assert.Empty(Directory.GetDirectories(world.CityDir(City), "Backup *"));
        }

        [Fact]
        public void Closing_the_game_during_a_load_does_not_mark_the_save_as_bad()
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            string slot = world.SlotDir(City, "autosave");
            core.Opening(slot, "1.2", NoMods());
            core.Quit();

            var next = world.NewCore();
            var opening = next.Start();
            Assert.NotNull(opening);                                 // still a safe start: perhaps the load did not end
            Assert.Equal(City, opening.City);
            Assert.True(opening.Quit);
            TestWorld.Idle(next);
            Assert.Equal(0, Of(next, At(8, 0)).FailedTicks);
        }

        [Fact]
        public void A_crash_during_a_load_marks_the_save()
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            core.Opening(world.SlotDir(City, "autosave"), "1.2", NoMods());
            world.Crash(core);

            var next = world.NewCore();
            Assert.False(next.Start().Quit);
            TestWorld.Idle(next);
            Assert.True(Of(next, At(8, 0)).FailedTicks > 0);
        }

        [Theory]
        [InlineData(0, false, 5, false)]    // first start
        [InlineData(0, true, 50, true)]     // the game could not read the file
        [InlineData(12, true, 12, false)]
        [InlineData(1, true, 2, false)]     // edited by hand
        [InlineData(999, true, 50, false)]
        public void Settings_that_cannot_be_read_do_not_lower_the_limit(int read, bool fileExists, int limit, bool unreadable)
        {
            Assert.Equal(limit, LimitRules.Limit(read, fileExists));
            Assert.Equal(unreadable, LimitRules.Unreadable(read, fileExists));
        }

        [Fact]
        public void The_marker_stays_until_the_first_scene_is_ready()
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            core.Opening(world.SlotDir(City, "autosave"), "1.2", NoMods());
            world.Crash(core);

            // Steam starts the game again: the first process loads the mods and ends before its first scene.
            var first = world.NewCore();
            Assert.NotNull(first.Start());
            first.Quit();
            var second = world.NewCore();
            Assert.NotNull(second.Start());
            second.NoOpening();
            Assert.False(File.Exists(world.Marker));
        }

        [Fact]
        public void A_new_city_soon_after_a_load_confirms_that_load()
        {
            var core = Started();
            AutosaveDone(core, At(8, 0));
            core.Opening(world.SlotDir(City, "autosave"), "1.2", NoMods());
            core.Loaded(true);
            Assert.True(File.Exists(world.Marker), "the first minute after a load is watched");
            core.NoOpening();
            Assert.False(File.Exists(world.Marker));
            TestWorld.Idle(core);
            Assert.True(Of(core, At(8, 0)).LoadedTicks > 0);
            core.Quit();
            Assert.False(File.Exists(world.Marker), "no load was in work");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_backup_folder_that_the_player_copied_is_a_backup_of_its_own(bool restart)
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            string first = Of(core, At(9, 0)).Folder;
            CopyFolder(first, first + " - Copy");
            if (restart)
            {
                core.Quit();
                core = Started();
            }
            else
            {
                core.Rescan();
            }
            TestWorld.Idle(core);
            var both = TestWorld.BackupsOf(core, City);
            Assert.Equal(2, both.Count);
            Assert.NotEqual(both[0].Id, both[1].Id);

            var copy = both.Single(b => b.Folder != first);
            core.SetKeep(copy.Id, true);
            TestWorld.Idle(core);
            Assert.False(TestWorld.BackupsOf(core, City).Single(b => b.Folder == first).Keep);
            core.Quit();
            var next = Started();
            Assert.True(TestWorld.BackupsOf(next, City).Single(b => b.Folder != first).Keep);
        }

        [Fact]
        public void The_restored_save_has_the_name_that_the_load_list_shows()
        {
            var core = Started();
            AutosaveDone(core, At(9, 0));
            Assert.True(core.Restore(Of(core, At(9, 0)).Id));
            TestWorld.Idle(core);
            var done = TestWorld.Events(core).Single(e => e.Type == GuardEventType.RestoreDone);
            Assert.True(world.Codec.TryRead(File.ReadAllBytes(Path.Combine(RestoredSlot(), "saveInfo.csm")), out SaveHead head));
            Assert.Equal(head.SaveName, Layout.SaveName(done.Detail));
        }
    }
}
