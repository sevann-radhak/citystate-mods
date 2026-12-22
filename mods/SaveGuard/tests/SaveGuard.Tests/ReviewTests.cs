using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // Edge cases of backups, limits and restores.
    public class ReviewTests : IDisposable
    {
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 8, 10, 33);
        private static readonly long T3 = TestWorld.Ticks(2026, 12, 22, 9, 10, 33);

        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static List<ModEntry> NoMods() => new List<ModEntry>();

        private GuardCore Started()
        {
            var core = world.NewCore();
            core.Start();
            return core;
        }

        // The test changes Saves itself: the files are no longer checked as the game's own.
        private void DeleteInSaves(string path, bool directory = false)
        {
            if (directory) Directory.Delete(path, true);
            else File.Delete(path);
            world.Forget(path);
        }

        private static void OverwriteInPlace(string path)
        {
            var bytes = File.ReadAllBytes(path);
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(bytes[i] ^ 0x55);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                fs.Write(bytes, 0, bytes.Length);
        }

        [Fact]
        public void Slot_without_flow_csm_and_terrains_gets_a_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            DeleteInSaves(Path.Combine(slot, "flow.csm"));
            DeleteInSaves(Path.Combine(slot, "terrains"), true);
            var core = Started();
            core.Saved(slot, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void Slot_without_a_core_file_gets_no_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            DeleteInSaves(Path.Combine(slot, "core", "misc.csm"));
            var core = Started();
            core.Saved(slot, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void Opened_snapshot_is_taken_only_for_a_complete_slot()
        {
            string incomplete = world.MakeSave("Alpha", "autosave", T1, true);
            DeleteInSaves(Path.Combine(incomplete, "core", "misc.csm"));
            var core = Started();
            core.Opening(incomplete, "1.2", NoMods());
            TestWorld.Idle(core);
            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));

            string complete = world.MakeSave("Alpha", "autosave2", T2, true);
            core.Opening(complete, "1.2", NoMods());
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"), b => b.Kind == BackupKind.Opened);
        }

        [Fact]
        public void Opening_another_save_confirms_the_previous_good_load_first()
        {
            string a = world.MakeSave("Alpha", "autosave", T1, true);
            string b = world.MakeSave("Beta", "autosave", T2, true);
            var core = Started();
            core.Opening(a, "1.2", NoMods());
            core.Loaded(true);
            core.Opening(b, "1.2", NoMods());
            TestWorld.Idle(core);
            Assert.True(TestWorld.Newest(core, "Alpha").LoadedTicks > 0,
                "the load of the first save must be confirmed when another save is opened");
            Assert.True(File.Exists(world.Marker), "the marker of the second load must exist");
        }

        [Fact]
        public void After_a_stop_the_marks_behind_a_queued_job_still_run()
        {
            string x = world.MakeSave("Alpha", "autosave", T1, true);
            var first = Started();
            first.Saved(x, "1.2", NoMods(), 0, false);
            TestWorld.Idle(first);
            string xId = TestWorld.BackupsOf(first, "Alpha").Single().Id;

            string y = world.MakeSave("Alpha", "slot2", T2, true);
            string z = world.MakeSave("Alpha", "slot3", T3, true);
            first.Paused = true;
            first.Saved(y, "1.2", NoMods(), 0, false);
            first.Saved(z, "1.2", NoMods(), 0, false);
            first.SetKeep(xId, true);
            first.Quit();

            var second = world.NewCore();
            second.Start();
            TestWorld.Idle(second);
            Assert.True(TestWorld.BackupsOf(second, "Alpha").Single(b => b.SaveTicks == T1).Keep,
                "the Keep mark queued behind the jobs must be written");
        }

        [Fact]
        public void Failed_restore_sets_no_label_and_changes_nothing_in_saves()
        {
            string x = world.MakeSave("Alpha", "autosave", T1, true);
            string y = world.MakeSave("Alpha", "slot2", T2, true);
            var core = Started();
            core.Saved(x, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            core.Saved(y, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);

            var old = TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T1);
            OverwriteInPlace(Path.Combine(old.Folder, "core", "misc.csm"));
            var before = TestWorld.Tree(world.Saves);

            Assert.True(core.Restore(old.Id), "Restore must start");
            TestWorld.Idle(core);

            var failed = TestWorld.Events(core).Where(e => e.Type == GuardEventType.RestoreFailed).ToList();
            Assert.Single(failed);
            Assert.Equal("damaged", failed[0].Detail);
            Assert.Equal("", TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T2).Replaced);
            Assert.Empty(TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T1).RestoredTicks);
            var after = TestWorld.Tree(world.Saves);
            Assert.True(before.Count == after.Count && before.All(kv => after.ContainsKey(kv.Key) && after[kv.Key] == kv.Value),
                TestWorld.DescribeDiff(before, after));
        }

        [Fact]
        public void When_start_fails_the_view_is_ready_and_one_message_is_sent()
        {
            File.WriteAllText(world.Backups, "a file where the backup folder must be");
            var core = world.NewCore();
            Assert.Null(core.Start());
            Assert.True(core.View.Ready, "the window must not wait for a list that never comes");
            var failed = TestWorld.Events(core).Where(e => e.Type == GuardEventType.BackupFailed).ToList();
            Assert.Single(failed);
        }

        [Fact]
        public void When_start_fails_the_view_says_so_and_saves_are_ignored()
        {
            File.WriteAllText(world.Backups, "a file has the name of the backup folder");
            var core = world.NewCore();
            Assert.Null(core.Start());
            Assert.True(core.View.Failed);
            Assert.True(core.View.Ready);
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            core.Opening(slot, "1.2", NoMods());
            core.Loaded(true);
            core.Saved(slot, "1.2", NoMods(), 0, false);
            core.Tick();
            core.Quit();
            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));
            Assert.True(File.Exists(world.Backups), "the file of the player stays");
        }

        [Fact]
        public void Queued_and_failed_jobs_do_not_replace_the_list_of_the_view()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Started();
            core.Saved(slot, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            var cities = core.View.Cities;
            core.Paused = true;
            string next = world.MakeSave("Alpha", "manual", T2, false);
            core.Saved(next, "1.2", NoMods(), 0, false);
            Assert.Equal(1, core.View.Jobs);
            Assert.Same(cities, core.View.Cities);
            core.Paused = false;
            TestWorld.Idle(core);
            Assert.Equal(0, core.View.Jobs);
            Assert.NotSame(cities, core.View.Cities);
        }

        [Fact]
        public void Changes_name_the_game_version_with_an_equals_sign()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Started();
            core.Saved(slot, "1.2", new List<ModEntry> { new ModEntry { Id = "a", Title = "Alpha mod", Version = "1" } }, 0, false);
            TestWorld.Idle(core);
            core.Opening(slot, "1.3", new List<ModEntry> { new ModEntry { Id = "b", Title = "Beta mod", Version = "2" } });
            core.Loaded(false);
            Assert.Equal(new[] { "= 1.2 > 1.3", "- Alpha mod", "+ Beta mod 2" }, core.LastOpening.Changes);
        }

        [Fact]
        public void A_file_line_with_an_unsafe_path_makes_the_backup_unreadable()
        {
            string[] unsafePaths = { "../outside.csm", "core/../../outside.csm", "/abs/x.csm", "\\abs\\x.csm", "C:x.csm", "" };
            foreach (var path in unsafePaths)
            {
                string file = Path.Combine(world.DataRoot, "unsafe", Guid.NewGuid().ToString("N"), BackupFile.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var info = new BackupInfo
                {
                    Id = "0123456789abcdef0123456789abcdef",
                    City = "Alpha",
                    Files = new List<FileEntry> { new FileEntry { Path = path, Hash = new string('a', 64), Size = 1, Time = 1 } },
                };
                BackupFile.Write(file, info);
                BackupInfo read;
                Assert.False(BackupFile.TryRead(file, out read), "an unsafe path must make the file unreadable: '" + path + "'");
            }

            string safe = Path.Combine(world.DataRoot, "safe", BackupFile.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(safe));
            BackupFile.Write(safe, new BackupInfo
            {
                Id = "0123456789abcdef0123456789abcdef",
                City = "Alpha",
                Files = new List<FileEntry> { new FileEntry { Path = "core/misc.csm", Hash = new string('a', 64), Size = 1, Time = 1 } },
            });
            BackupInfo ok;
            Assert.True(BackupFile.TryRead(safe, out ok), "a relative path below the folder must be accepted");
        }

        [Fact]
        public void A_city_that_is_not_a_folder_name_makes_the_backup_unreadable()
        {
            string[] unsafeCities = { "..", ".", "..\\Saves", "a/b", "C:\\x" };
            foreach (var city in unsafeCities)
            {
                string file = Path.Combine(world.DataRoot, "unsafe-city", Guid.NewGuid().ToString("N"), BackupFile.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                BackupFile.Write(file, new BackupInfo { Id = "0123456789abcdef0123456789abcdef", City = city });
                BackupInfo read;
                Assert.False(BackupFile.TryRead(file, out read), "the city becomes a folder, so it must be a folder name: '" + city + "'");
            }
        }

        [Fact]
        public void Rescan_keeps_a_known_backup_when_its_list_is_damaged()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Started();
            core.Saved(slot, "1.2", NoMods(), 0, false);
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            File.WriteAllText(Path.Combine(backup.Folder, BackupFile.FileName), "damaged");
            core.Rescan();
            TestWorld.Idle(core);
            var after = Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
            Assert.Equal(backup.Id, after.Id);
            Assert.Equal(backup.Files.Count, after.Files.Count);
        }
    }
}
