using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class RestoreTests : IDisposable
    {
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 8, 10, 33);
        private static readonly Regex FolderName = new Regex(@"^Backup \d{4} \d{2} \d{2} \d{2} \d{2}_\d{8}_\d{9}$");
        private static readonly Regex SaveName = new Regex(@"^[A-Za-z0-9]+( [A-Za-z0-9]+)*$");

        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static void OverwriteInPlace(string path)
        {
            var bytes = File.ReadAllBytes(path);
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(bytes[i] ^ 0x55);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                fs.Write(bytes, 0, bytes.Length);
        }

        private GuardCore CoreWithBackup(string slot)
        {
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
            return core;
        }

        private string RestoredFolder(string city)
        {
            return Directory.GetDirectories(world.CityDir(city)).Single(d => Path.GetFileName(d).StartsWith("Backup "));
        }

        private SaveHead ReadHead(string saveFolder)
        {
            SaveHead head;
            Assert.True(world.Codec.TryRead(File.ReadAllBytes(Path.Combine(saveFolder, "saveInfo.csm")), out head),
                "the restored saveInfo.csm must be readable");
            return head;
        }

        [Fact]
        public void Restore_never_changes_an_existing_save()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            var before = TestWorld.Tree(world.Saves);
            Assert.True(core.Restore(TestWorld.Newest(core, "Alpha").Id), "Restore must start");
            TestWorld.Idle(core);
            var after = TestWorld.Tree(world.Saves);
            var changed = before.Where(kv => !after.ContainsKey(kv.Key) || after[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
            Assert.Empty(changed);
        }

        [Fact]
        public void Restore_adds_exactly_one_folder_with_the_backup_name()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            int before = Directory.GetDirectories(world.CityDir("Alpha")).Length;
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.Equal(before + 1, Directory.GetDirectories(world.CityDir("Alpha")).Length);
            Assert.True(FolderName.IsMatch(Path.GetFileName(RestoredFolder("Alpha"))), "the restored folder name must be Backup yyyy MM dd HH mm_<UTC stamp>");
        }

        [Fact]
        public void Restored_save_name_is_23_characters_of_letters_digits_and_single_spaces()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            var head = ReadHead(RestoredFolder("Alpha"));
            Assert.Equal(23, head.SaveName.Length);
            Assert.True(SaveName.IsMatch(head.SaveName), "the save name must be letters, digits and single spaces: " + head.SaveName);
            Assert.Equal("Backup 2026 12 22 04 10", head.SaveName);
        }

        [Fact]
        public void Restored_save_is_not_an_autosave()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.False(ReadHead(RestoredFolder("Alpha")).AutoSave, "the restored save must not be an autosave");
        }

        [Fact]
        public void Restored_save_has_the_highest_ticks_even_when_a_save_has_a_date_in_the_future()
        {
            long future = TestWorld.Ticks(2030, 6, 1, 12, 0, 0);
            world.MakeSave("Alpha", "future-save", future, false);
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.True(ReadHead(RestoredFolder("Alpha")).Ticks > future,
                "the restored save must have more ticks than every save in Saves, so that the game opens it first");
        }

        [Fact]
        public void Restored_save_has_the_same_city_data_as_the_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            var backup = TestWorld.Newest(core, "Alpha");
            var backupTree = TestWorld.Tree(backup.Folder);
            backupTree.Remove(BackupFile.FileName);
            backupTree.Remove("saveInfo.csm");

            core.Restore(backup.Id);
            TestWorld.Idle(core);
            string restored = RestoredFolder("Alpha");
            Assert.False(File.Exists(Path.Combine(restored, BackupFile.FileName)), "save-guard.txt must not be copied into the save");
            var restoredTree = TestWorld.Tree(restored);
            restoredTree.Remove("saveInfo.csm");
            string diff = TestWorld.DescribeDiff(backupTree, restoredTree);
            Assert.True(diff.Length == 0, "the restored files differ from the backup: " + diff);
        }

        [Fact]
        public void Restore_of_a_damaged_backup_fails_as_damaged_and_changes_nothing()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            var backup = TestWorld.Newest(core, "Alpha");
            OverwriteInPlace(Path.Combine(backup.Folder, "core", "misc.csm"));
            var before = TestWorld.Tree(world.Saves);

            Assert.True(core.Restore(backup.Id), "Restore must start for an existing backup");
            TestWorld.Idle(core);

            var failed = TestWorld.Events(core).Where(e => e.Type == GuardEventType.RestoreFailed).ToList();
            Assert.Single(failed);
            Assert.Equal("damaged", failed[0].Detail);
            Assert.Equal(before.Count, TestWorld.Tree(world.Saves).Count);
            Assert.DoesNotContain(Directory.GetDirectories(world.CityDir("Alpha")), d => Path.GetFileName(d).StartsWith("Backup "));
            Assert.False(Directory.Exists(Path.Combine(world.Backups, ".staging")) &&
                Directory.GetDirectories(Path.Combine(world.Backups, ".staging"), "restore-*").Any(),
                "a failed restore must delete its staging folder");
        }

        [Fact]
        public void Restore_works_for_a_backup_without_a_file_list()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            File.Delete(Path.Combine(TestWorld.Newest(core, "Alpha").Folder, BackupFile.FileName));
            core.Rescan();
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);

            core.Restore(backup.Id);
            TestWorld.Idle(core);
            Assert.Contains(TestWorld.Events(core), e => e.Type == GuardEventType.RestoreDone);
            Assert.True(Directory.Exists(RestoredFolder("Alpha")));
        }

        [Fact]
        public void Restore_creates_the_city_folder_when_the_player_removed_it()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            world.Forget(world.CityDir("Alpha"));
            Directory.Delete(world.CityDir("Alpha"), true);

            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.True(Directory.Exists(world.CityDir("Alpha")), "Restore must create Saves\\Alpha when it is missing");
            Assert.Single(Directory.GetDirectories(world.CityDir("Alpha")));
        }

        [Fact]
        public void Restore_marks_the_newest_backup_as_restore_when_it_is_not_the_restored_one()
        {
            string first = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(first);
            string second = world.NextSave(first, "Alpha", "autosave2", T2, 1, true);
            core.Saved(second, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);

            var older = TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T1);
            core.Restore(older.Id);
            TestWorld.Idle(core);
            Assert.Equal("restore", TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T2).Replaced);
        }

        [Fact]
        public void Restore_adds_the_new_ticks_to_restored_ticks_of_the_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.Newest(core, "Alpha").RestoredTicks);
        }

        [Fact]
        public void Restore_sends_RestoreDone_for_the_city()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            core.Restore(TestWorld.Newest(core, "Alpha").Id);
            TestWorld.Idle(core);
            Assert.True(TestWorld.Events(core).Any(e => e.Type == GuardEventType.RestoreDone && e.City == "Alpha"),
                "RestoreDone must be sent for city Alpha");
        }

        [Fact]
        public void Restore_returns_false_for_an_unknown_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            Assert.False(core.Restore("00000000000000000000000000000000"), "Restore must return false when the backup is gone");
        }

        [Fact]
        public void Restore_is_refused_while_another_restore_runs()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = CoreWithBackup(slot);
            var id = TestWorld.Newest(core, "Alpha").Id;
            core.Paused = true;
            Assert.True(core.Restore(id), "the first Restore must start");
            Assert.False(core.Restore(id), "a second Restore while one runs must return false");
            core.Paused = false;
            TestWorld.Idle(core);
        }
    }
}
