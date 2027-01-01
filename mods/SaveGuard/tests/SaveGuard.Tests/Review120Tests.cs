using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // The faults that the review of 1.2.0 found. Each test here failed before its correction.
    public class Review120Tests : IDisposable
    {
        private static readonly List<ModEntry> NoMods = new List<ModEntry>();
        private static readonly long T0 = TestWorld.Ticks(2026, 12, 20, 6, 0, 0);
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 21, 6, 0, 0);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 7, 0, 0);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private GuardCore Start()
        {
            var core = world.NewCore();
            core.Start();
            TestWorld.Idle(core);
            return core;
        }

        private static int Failures(GuardCore core) => TestWorld.Events(core).Count(e => e.Type == GuardEventType.BackupFailed);

        private bool Logged(string text)
        {
            lock (world.Messages) return world.Messages.Any(m => m.Contains(text));
        }

        // SG-1
        [Fact]
        public void A_save_that_cannot_be_read_gives_one_message_and_its_cause_in_the_log()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            File.WriteAllText(Path.Combine(slot, "saveInfo.csm"), "a format of a later game");
            var core = Start();

            core.Saved(slot, "1.2", NoMods, 0, false);
            core.Saved(slot, "1.2", NoMods, 0, false);
            TestWorld.Idle(core);

            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));
            Assert.Equal(1, Failures(core));
            Assert.True(Logged("no backup of Alpha"), "the log must say which city has no backup, and why");
        }

        // SG-1
        [Fact]
        public void A_save_without_a_core_file_gives_a_message()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            File.Delete(Path.Combine(slot, "core", "roads.csm"));
            var core = Start();

            core.Saved(slot, "1.2", NoMods, 0, false);

            Assert.Equal(1, Failures(core));
            Assert.True(Logged("no backup of Alpha"));
        }

        // SG-1, for the safety copy: the update changed the format, so no city can be copied.
        [Fact]
        public void A_safety_copy_that_can_read_no_save_says_so()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            File.WriteAllText(Path.Combine(slot, "saveInfo.csm"), "a format of a later game");
            var core = Start();

            core.SafetyCopy("1.2", "1.1", T2, true);

            Assert.Equal(1, Failures(core));
            Assert.True(Logged("no safety copy of Alpha"));
        }

        // SG-2
        [Fact]
        public void The_second_window_makes_backups_when_the_first_one_closes()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var first = Start();
            var second = Start();
            Assert.True(second.View.Passive);

            first.Quit();
            world.Utc = world.Utc.AddSeconds(30);
            second.Tick();
            second.Saved(slot, "1.2", NoMods, 0, false);
            TestWorld.Idle(second);

            Assert.False(second.View.Passive);
            Assert.Single(TestWorld.BackupsOf(second, "Alpha"));
        }

        // SG-3
        [Fact]
        public void The_old_autosave_is_copied_when_the_first_save_of_a_new_city_with_that_name_is_manual()
        {
            world.MakeSave("Alpha", "autosave", T1, true);
            world.MakeSave("Alpha", "autosave_previous", T0, true);
            var core = Start();

            string manual = world.Game("Alpha").Manual("mine", new SaveSpec { City = "Alpha", Ticks = T2, Revision = 0 });
            core.Saved(manual, "1.2", NoMods, 0, true);
            TestWorld.Idle(core);

            Assert.Equal(new[] { T0, T1, T2 }, TestWorld.BackupsOf(core, "Alpha").Select(b => b.SaveTicks).OrderBy(t => t));
        }

        // SG-4
        [Fact]
        public void A_load_that_nobody_announced_does_not_mark_the_last_opened_save()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();
            core.Opening(slot, "1.2", NoMods);
            core.NoOpening();   // the game went to another scene: that load is over

            core.Loaded(true);
            world.Utc = world.Utc.AddSeconds(61);
            core.Tick();
            TestWorld.Idle(core);

            Assert.Equal(0, Assert.Single(TestWorld.BackupsOf(core, "Alpha")).LoadedTicks);
        }

        // SG-4, the other mark
        [Fact]
        public void A_failed_load_that_nobody_announced_does_not_mark_the_last_opened_save()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();
            core.Opening(slot, "1.2", NoMods);
            core.NoOpening();

            core.Loaded(false);
            TestWorld.Idle(core);

            Assert.Equal(0, Assert.Single(TestWorld.BackupsOf(core, "Alpha")).FailedTicks);
            Assert.Null(core.LastOpening);
        }

        // New: an antivirus can hold a new file for a moment. Three tries in a few milliseconds were all inside that moment.
        [Fact]
        public void A_file_in_use_for_a_moment_does_not_lose_the_backup()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();
            using (new FileStream(Path.Combine(slot, "flow.csm"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                core.Saved(slot, "1.2", NoMods, 0, false);
                Thread.Sleep(300);
            }
            TestWorld.Idle(core);

            Assert.Single(TestWorld.BackupsOf(core, "Alpha"));
            Assert.Equal(0, Failures(core));
        }

        // New: the file changed after the snapshot and no later save came. Only the log said that there is no backup.
        [Fact]
        public void A_dropped_backup_without_a_later_one_gives_a_message()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();
            world.Forget(slot);
            core.Paused = true;
            core.Saved(slot, "1.2", NoMods, 0, false);
            File.AppendAllText(Path.Combine(slot, "flow.csm"), "changed in place");
            core.Paused = false;
            TestWorld.Idle(core);

            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));
            Assert.Equal(1, Failures(core));
        }
    }
}
