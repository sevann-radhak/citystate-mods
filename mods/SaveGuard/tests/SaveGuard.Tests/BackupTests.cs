using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class BackupTests : IDisposable
    {
        private static readonly long Ticks1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static string Native(string relative) => relative.Replace('/', '\\');

        private static void OverwriteInPlace(string path)
        {
            var bytes = File.ReadAllBytes(path);
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(bytes[i] ^ 0x55);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                fs.Write(bytes, 0, bytes.Length);
        }

        private void SaveAndWait(GuardCore core, string slot)
        {
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
        }

        [Fact]
        public void Backup_is_a_normal_save_folder_with_the_same_files_and_a_data_file()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);

            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);
            Assert.True(Directory.Exists(backup.Folder), "the backup folder must exist: " + backup.Folder);
            Assert.True(File.Exists(Path.Combine(backup.Folder, BackupFile.FileName)), "the backup must have save-guard.txt");
            foreach (var kv in TestWorld.Tree(slot))
            {
                string copy = Path.Combine(backup.Folder, Native(kv.Key));
                Assert.True(File.Exists(copy), "the backup must have " + kv.Key);
                Assert.Equal(kv.Value, TestWorld.Sha(copy));
            }
        }

        [Fact]
        public void Backup_folder_name_uses_local_time_and_the_kind_of_the_save()
        {
            string auto = world.MakeSave("Alpha", "autosave", Ticks1, true);
            string manual = world.MakeSave("Alpha", "manual-1", TestWorld.Ticks(2026, 12, 22, 8, 0, 0), false);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, auto);
            SaveAndWait(core, manual);

            var names = world.BackupFolders("Alpha").Select(Path.GetFileName).OrderBy(n => n).ToList();
            Assert.Equal(new List<string> { "2026-12-22 04.10.33 Autosave", "2026-12-22 05.00.00 Manual" }, names);
        }

        [Fact]
        public void Backup_folder_name_gets_a_number_when_the_name_is_taken()
        {
            string first = world.MakeSave("Alpha", "a1", Ticks1, true);
            string second = world.MakeSave("Alpha", "a2", Ticks1 + 1000, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, first);
            SaveAndWait(core, second);

            var names = world.BackupFolders("Alpha").Select(Path.GetFileName).OrderBy(n => n).ToList();
            Assert.Equal(new List<string> { "2026-12-22 04.10.33 Autosave", "2026-12-22 04.10.33 Autosave (2)" }, names);
        }

        [Fact]
        public void Backups_of_the_same_city_get_increasing_seq_numbers()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            long first = TestWorld.Newest(core, "Alpha").Seq;

            string next = world.NextSave(slot, "Alpha", "autosave2", Ticks1 + TimeSpan.TicksPerMinute, 1, true);
            SaveAndWait(core, next);
            Assert.Equal(first + 1, TestWorld.Newest(core, "Alpha").Seq);
        }

        [Fact]
        public void Backup_skips_tmp_and_old_names_in_the_slot_and_in_terrains()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            File.WriteAllText(Path.Combine(slot, "flow.csm.old"), "old");
            File.WriteAllText(Path.Combine(slot, "saveInfo.csm.tmp"), "tmp");
            Directory.CreateDirectory(Path.Combine(slot, "core.old"));
            File.WriteAllText(Path.Combine(slot, "core.old", "misc.csm"), "old core");
            File.WriteAllText(Path.Combine(slot, "terrains", "0_0.csm.old"), "old terrain");
            File.WriteAllText(Path.Combine(slot, "terrains", "1_0.csm.tmp"), "tmp terrain");

            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);

            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);
            foreach (var rel in new[] { "flow.csm.old", "saveInfo.csm.tmp", "core.old", "terrains/0_0.csm.old", "terrains/1_0.csm.tmp" })
                Assert.False(File.Exists(Path.Combine(backup.Folder, Native(rel))) || Directory.Exists(Path.Combine(backup.Folder, Native(rel))),
                    "the backup must not contain " + rel);
            Assert.False(backup.Files.Any(f => f.Path.EndsWith(".old") || f.Path.EndsWith(".tmp")),
                "the file list must not contain .old or .tmp names outside core\\mods");
            Assert.True(File.Exists(Path.Combine(backup.Folder, "core", "misc.csm")), "the backup must keep core\\misc.csm");
        }

        [Fact]
        public void Backup_keeps_tmp_and_old_names_inside_core()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            string mods = Path.Combine(slot, "core", "mods", TestWorld.ModId);
            Directory.CreateDirectory(mods);
            File.WriteAllText(Path.Combine(mods, "cache.tmp"), "cache");
            File.WriteAllText(Path.Combine(mods, "extra.old"), "extra");
            File.WriteAllText(Path.Combine(slot, "core", "notes.tmp"), "notes");

            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);

            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);
            Assert.True(File.Exists(Path.Combine(backup.Folder, "core", "mods", TestWorld.ModId, "cache.tmp")), "core\\mods\\<id>\\*.tmp must be in the backup");
            Assert.True(File.Exists(Path.Combine(backup.Folder, "core", "mods", TestWorld.ModId, "extra.old")), "core\\mods\\<id>\\*.old must be in the backup");
            Assert.True(File.Exists(Path.Combine(backup.Folder, "core", "notes.tmp")), "core\\*.tmp must be in the backup");
        }

        [Fact]
        public void Backup_shares_no_physical_file_with_Saves()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);

            foreach (var rel in new[] { "core/misc.csm", "terrains/0_0.csm", "flow.csm", "saveInfo.csm" })
            {
                string saveFile = Path.Combine(slot, Native(rel));
                string before = TestWorld.Sha(saveFile);
                OverwriteInPlace(Path.Combine(backup.Folder, Native(rel)));
                Assert.Equal(before, TestWorld.Sha(saveFile));
            }
        }

        [Fact]
        public void Equal_file_of_two_backups_is_one_physical_file()
        {
            string slot1 = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot1);
            var first = TestWorld.Newest(core, "Alpha");

            string slot2 = world.NextSave(slot1, "Alpha", "autosave2", Ticks1 + TimeSpan.TicksPerMinute, 1, true);
            SaveAndWait(core, slot2);
            var second = TestWorld.Newest(core, "Alpha");
            Assert.NotEqual(first.Seq, second.Seq);

            string rel = Native("terrains/0_0.csm");
            OverwriteInPlace(Path.Combine(first.Folder, rel));
            byte[] changed = File.ReadAllBytes(Path.Combine(first.Folder, rel));
            Assert.Equal(changed, File.ReadAllBytes(Path.Combine(second.Folder, rel)));
        }

        [Fact]
        public void Damaged_source_is_not_linked_and_the_next_backup_is_correct()
        {
            string slot1 = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core1 = world.NewCore();
            core1.Start();
            SaveAndWait(core1, slot1);
            var first = TestWorld.Newest(core1, "Alpha");
            string rel = Native("terrains/0_0.csm");
            OverwriteInPlace(Path.Combine(first.Folder, rel));
            core1.Quit();

            string slot2 = world.NextSave(slot1, "Alpha", "autosave2", Ticks1 + TimeSpan.TicksPerMinute, 1, true);
            var core2 = world.NewCore();
            core2.Start();
            SaveAndWait(core2, slot2);
            var second = TestWorld.Newest(core2, "Alpha");
            Assert.NotNull(second);
            Assert.Equal(TestWorld.Sha(Path.Combine(slot2, rel)), TestWorld.Sha(Path.Combine(second.Folder, rel)));
        }

        [Fact]
        public void Low_space_gives_LowSpace_and_no_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            world.FreeBytes = 0;
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            var events = TestWorld.Events(core);
            Assert.True(events.Any(e => e.Type == GuardEventType.LowSpace && e.City == "Alpha"), "LowSpace must be sent for city Alpha");
            Assert.Empty(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void BackupDone_is_sent_for_a_new_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            var events = TestWorld.Events(core);
            Assert.True(events.Any(e => e.Type == GuardEventType.BackupDone && e.City == "Alpha"), "BackupDone must be sent for city Alpha");
        }

        [Fact]
        public void Saved_does_nothing_while_save_inprogress_exists()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            File.WriteAllText(Path.Combine(slot, "save.inprogress"), "");
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            Assert.Empty(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void Saved_does_nothing_when_saveInfo_is_missing()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            File.Delete(Path.Combine(slot, "saveInfo.csm"));
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            Assert.Empty(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void Saved_does_nothing_when_the_save_folder_is_not_complete()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            File.Delete(Path.Combine(slot, "core", "economy.csm"));
            var core = world.NewCore();
            core.Start();
            SaveAndWait(core, slot);
            Assert.Empty(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void Snapshot_is_made_on_the_calling_thread_and_the_job_waits_while_paused()
        {
            string slot = world.MakeSave("Alpha", "autosave", Ticks1, true);
            var core = world.NewCore();
            core.Start();
            core.Paused = true;
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);

            string staging = Path.Combine(world.Backups, ".staging");
            Assert.Single(Directory.GetFiles(staging, "snapshot.txt", SearchOption.AllDirectories));
            Assert.Empty(world.BackupFolders("Alpha"));

            core.Paused = false;
            TestWorld.Idle(core);
            Assert.Single(world.BackupFolders("Alpha"));
        }
    }
}
