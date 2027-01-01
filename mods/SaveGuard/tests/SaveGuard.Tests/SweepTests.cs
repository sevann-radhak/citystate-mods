using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // The safety copy after a game update: copies and labels only. No backup is removed, and Saves is not written.
    public class SweepTests : IDisposable
    {
        private const long OneGb = 1024L * 1024 * 1024;
        private static readonly long T0 = TestWorld.Ticks(2026, 12, 22, 6, 0, 0);
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 8, 0, 0);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private GuardCore Start()
        {
            var core = world.NewCore();
            core.Start();
            TestWorld.Idle(core);
            return core;
        }

        private void Save(GuardCore core, string slot, string game)
        {
            core.Saved(slot, game, new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
        }

        [Fact]
        public void A_city_without_a_backup_gets_a_copy_labelled_with_the_old_and_the_new_version()
        {
            string slot = world.MakeSave("Beta", "autosave", T1, true);
            var before = TestWorld.Tree(world.Saves);
            var core = Start();

            var result = core.SafetyCopy("1.2", "1.1", T1, true);
            TestWorld.Idle(core);

            Assert.True(result.Ran);
            Assert.True(result.Stored);
            Assert.Equal(1, result.Copies);
            var backup = Assert.Single(TestWorld.BackupsOf(core, "Beta"));
            Assert.Equal("1.1", backup.Game);
            Assert.Equal("1.2", backup.BeforeGame);
            Assert.Equal(BackupKind.Opened, backup.Kind);
            Assert.False(backup.ModsKnown);
            Assert.Equal(T1, backup.SaveTicks);
            Assert.Contains("Opened", Path.GetFileName(backup.Folder));
            Assert.Equal("", TestWorld.DescribeDiff(before, TestWorld.Tree(world.Saves)));
            Assert.Equal("", TestWorld.DescribeDiff(TestWorld.Tree(slot), TestWorld.Tree(backup.Folder)
                .Where(kv => kv.Key != BackupFile.FileName).ToDictionary(kv => kv.Key, kv => kv.Value)));
        }

        [Fact]
        public void A_save_of_the_last_session_that_is_already_backed_up_only_gets_the_label()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();
            Save(core, slot, "1.1");
            Assert.Equal("", TestWorld.Newest(core, "Alpha").BeforeGame);

            var result = core.SafetyCopy("1.2", "1.1", T1, true);
            TestWorld.Idle(core);

            Assert.Equal(0, result.Copies);
            Assert.Equal(1, result.Marked);
            Assert.True(result.Stored);
            var backup = Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
            Assert.Equal("1.2", backup.BeforeGame);
            Assert.Equal("1.1", backup.Game);
        }

        [Fact]
        public void A_save_newer_than_the_last_session_is_copied_without_label()
        {
            world.MakeSave("Beta", "autosave", T2, true);
            var core = Start();

            var result = core.SafetyCopy("1.2", "1.1", T1, true);
            TestWorld.Idle(core);

            Assert.Equal(1, result.Copies);
            var backup = Assert.Single(TestWorld.BackupsOf(core, "Beta"));
            Assert.Equal("", backup.Game);
            Assert.Equal("", backup.BeforeGame);
        }

        [Fact]
        public void The_sweep_removes_no_backup_even_over_the_limit()
        {
            string auto = world.MakeSave("Alpha", "autosave", T1, true);
            string manual = world.MakeSave("Alpha", "manual-1", T2, false);
            world.MakeSave("Beta", "autosave", T0, true);
            var core = Start();
            Save(core, auto, "1.1");
            Save(core, manual, "1.1");
            var alphaBefore = TestWorld.BackupsOf(core, "Alpha").Select(b => b.Id).OrderBy(x => x).ToList();
            Assert.Equal(2, alphaBefore.Count);

            // Over the limit and with a maximum of one backup per city: a normal save would remove backups here.
            core.LimitBytes = 0;
            core.MaxPerCity = 1;
            var result = core.SafetyCopy("1.2", "1.1", T2, true);
            TestWorld.Idle(core);

            Assert.True(result.Stored);
            Assert.Equal(1, result.Copies);
            Assert.Equal(1, result.Marked);
            var alphaAfter = TestWorld.BackupsOf(core, "Alpha");
            Assert.Equal(alphaBefore, alphaAfter.Select(b => b.Id).OrderBy(x => x).ToList());
            Assert.Equal("1.2", alphaAfter.Single(b => b.SaveTicks == T2).BeforeGame);
            Assert.Single(TestWorld.BackupsOf(core, "Beta"));
            Assert.Equal(2, world.BackupFolders("Alpha").Length);
            Assert.Equal(1, world.BackupFolders("Beta").Length);
            Assert.Empty(result.NoSpace);
        }

        [Fact]
        public void A_city_that_does_not_fit_is_skipped_and_nothing_is_removed()
        {
            string auto = world.MakeSave("Alpha", "autosave", T1, true);
            string manual = world.MakeSave("Alpha", "manual-1", T2, false);
            world.MakeSave("Beta", "autosave", T0, true);
            var core = Start();
            Save(core, auto, "1.1");
            Save(core, manual, "1.1");
            var alphaBefore = TestWorld.BackupsOf(core, "Alpha").Select(b => b.Id).OrderBy(x => x).ToList();

            // Exactly the reserve of 1 GB is free: no copy fits.
            world.FreeBytes = OneGb;
            var result = core.SafetyCopy("1.2", "1.1", T2, true);
            TestWorld.Idle(core);

            Assert.True(result.Stored, "a city that does not fit does not block the stored version");
            Assert.Equal(0, result.Copies);
            Assert.Equal(new[] { "Beta" }, result.NoDisk);
            Assert.Empty(result.NoSpace);
            Assert.Empty(TestWorld.BackupsOf(core, "Beta"));
            Assert.Equal(alphaBefore, TestWorld.BackupsOf(core, "Alpha").Select(b => b.Id).OrderBy(x => x).ToList());
            Assert.Equal(1, result.Marked);
        }

        [Fact]
        public void With_backups_off_nothing_happens_and_the_version_is_not_stored()
        {
            world.MakeSave("Beta", "autosave", T1, true);
            var core = Start();
            core.Enabled = false;

            var result = core.SafetyCopy("1.2", "1.1", T1, true);
            var button = core.BackupAll();
            TestWorld.Idle(core);

            Assert.False(result.Ran);
            Assert.False(result.Stored);
            Assert.False(button.Ran);
            Assert.Empty(TestWorld.BackupsOf(core, "Beta"));
        }

        [Fact]
        public void With_the_automatic_option_off_the_version_is_stored_and_nothing_is_copied()
        {
            world.MakeSave("Beta", "autosave", T1, true);
            var core = Start();

            var result = core.SafetyCopy("1.2", "1.1", T1, false);
            TestWorld.Idle(core);

            Assert.False(result.Ran);
            Assert.True(result.Stored);
            Assert.Empty(TestWorld.BackupsOf(core, "Beta"));
        }

        [Fact]
        public void Without_an_update_the_version_is_stored_and_nothing_is_copied()
        {
            world.MakeSave("Beta", "autosave", T1, true);
            var core = Start();

            var result = core.SafetyCopy("1.2", "1.2", T1, true);
            var unknown = core.SafetyCopy("1.3", "", 0, true);
            TestWorld.Idle(core);

            Assert.False(result.Ran);
            Assert.True(result.Stored);
            Assert.True(unknown.Stored, "a player with no stored version only stores the version");
            Assert.Empty(TestWorld.BackupsOf(core, "Beta"));
        }

        [Fact]
        public void The_button_copies_every_city_without_label_or_mark()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            world.MakeSave("Beta", "autosave", T1, true);
            var core = Start();
            Save(core, slot, "1.1");

            var result = core.BackupAll();
            TestWorld.Idle(core);

            Assert.True(result.Ran);
            Assert.False(result.Stored, "the button does not store a version");
            Assert.Equal(1, result.Copies);
            Assert.Equal(0, result.Marked);
            var beta = Assert.Single(TestWorld.BackupsOf(core, "Beta"));
            Assert.Equal("", beta.Game);
            Assert.Equal("", beta.BeforeGame);
            Assert.Equal("", TestWorld.Newest(core, "Alpha").BeforeGame);
        }

        [Fact]
        public void A_resumed_sweep_job_does_not_thin_the_backups_of_its_city()
        {
            string old = world.MakeSave("Beta", "a", T0, true);
            var first = world.NewCore();
            first.Start();
            TestWorld.Idle(first);
            Save(first, old, "1.1");
            world.MakeSave("Beta", "b", T1, true);
            first.Paused = true;
            var planned = first.SafetyCopy("1.2", "1.1", T1, true);
            Assert.Equal(1, planned.Copies);
            first.Quit();

            var second = world.NewCore();
            second.MaxPerCity = 1;
            second.Start();
            TestWorld.Idle(second);

            var backups = TestWorld.BackupsOf(second, "Beta");
            Assert.Equal(2, backups.Count);
            Assert.Single(backups.Where(b => b.BeforeGame == "1.2"));
        }
    }
}
