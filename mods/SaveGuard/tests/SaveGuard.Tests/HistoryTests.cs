using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class HistoryTests : IDisposable
    {
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 8, 10, 33);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static List<ModEntry> Mods(params ModEntry[] mods) => mods.ToList();

        private static readonly ModEntry Alpha = TestWorld.Mod("alpha", "Alpha", "1.0");
        private static readonly ModEntry Beta = TestWorld.Mod("beta", "Beta", "1.0");

        [Fact]
        public void The_same_save_twice_makes_one_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(), 0, false);
            core.Saved(slot, "1.2", Mods(), 0, false);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void A_save_with_a_waiting_job_is_already_in_the_history()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Paused = true;
            core.Saved(slot, "1.2", Mods(), 0, false);
            core.Saved(slot, "1.2", Mods(), 0, false);
            core.Paused = false;
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void A_restored_save_is_in_the_history_through_its_restored_ticks()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(), 0, false);
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.True(core.Restore(backup.Id), "Restore must start for an existing backup");
            TestWorld.Idle(core);

            string restored = Directory.GetDirectories(world.CityDir("Alpha")).Single(d => Path.GetFileName(d).StartsWith("Backup "));
            core.Saved(restored, "1.2", Mods(), 0, false);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void Opening_a_save_that_is_not_in_the_history_makes_an_opened_backup_without_game_data()
        {
            string slot = world.MakeSave("Alpha", "manual-1", T1, false);
            var core = world.NewCore();
            core.Start();
            core.Opening(slot, "1.2", Mods(Alpha));
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);
            Assert.Equal(BackupKind.Opened, backup.Kind);
            Assert.Equal("", backup.Game);
            Assert.False(backup.ModsKnown, "an opened backup has no mod list, so ModsKnown must be false");
        }

        [Fact]
        public void Opening_a_save_that_is_in_the_history_makes_no_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(Alpha), 0, false);
            TestWorld.Idle(core);
            core.Opening(slot, "1.2", Mods(Alpha));
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void Opening_an_older_save_marks_the_newest_backup_as_replaced_older()
        {
            string newer = world.MakeSave("Alpha", "autosave", T2, true);
            string older = world.MakeSave("Alpha", "manual-old", T1, false);
            var core = world.NewCore();
            core.Start();
            core.Saved(newer, "1.2", Mods(Alpha), 0, false);
            TestWorld.Idle(core);
            core.Opening(older, "1.2", Mods(Alpha));
            TestWorld.Idle(core);

            var newerBackup = TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T2);
            Assert.Equal("older", newerBackup.Replaced);
            Assert.Contains(TestWorld.BackupsOf(core, "Alpha"), b => b.SaveTicks == T1 && b.Kind == BackupKind.Opened);
        }

        [Fact]
        public void A_new_game_version_marks_the_last_backup_before_the_game_update()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(Alpha), 0, false);
            TestWorld.Idle(core);
            core.Opening(slot, "1.3", Mods(Alpha));
            TestWorld.Idle(core);
            Assert.Equal("1.3", TestWorld.Newest(core, "Alpha").BeforeGame);
        }

        [Fact]
        public void A_mod_change_marks_the_last_backup_before_mod_changes_with_the_changes()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(Alpha), 0, false);
            TestWorld.Idle(core);
            core.Opening(slot, "1.2", Mods(Beta));
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.Contains("- Alpha", backup.BeforeMods);
            Assert.Contains("+ Beta 1.0", backup.BeforeMods);
            Assert.Equal("", backup.BeforeGame);
        }

        [Fact]
        public void Opening_with_no_change_marks_nothing()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(Alpha), 0, false);
            TestWorld.Idle(core);
            core.Opening(slot, "1.2", Mods(Alpha));
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.Equal("", backup.BeforeGame);
            Assert.Empty(backup.BeforeMods);
            Assert.Equal("", backup.Replaced);
        }

        [Fact]
        public void New_city_with_an_old_name_snapshots_the_previous_autosave_and_marks_it_newCity()
        {
            string previous = world.MakeSave("Alpha", "autosave_previous", T1, true);
            string current = world.MakeSave("Alpha", "autosave", T2, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(current, "1.2", Mods(Alpha), 0, true);
            TestWorld.Idle(core);

            var old = TestWorld.BackupsOf(core, "Alpha").Single(b => b.SaveTicks == T1);
            Assert.Equal(BackupKind.Opened, old.Kind);
            Assert.Equal("newCity", old.Replaced);
            Assert.Contains(TestWorld.BackupsOf(core, "Alpha"), b => b.SaveTicks == T2);
        }

        [Fact]
        public void New_city_without_a_previous_autosave_makes_only_the_normal_backup()
        {
            string current = world.MakeSave("Alpha", "autosave", T2, true);
            var core = world.NewCore();
            core.Start();
            core.Saved(current, "1.2", Mods(Alpha), 0, true);
            TestWorld.Idle(core);
            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
        }
    }
}
