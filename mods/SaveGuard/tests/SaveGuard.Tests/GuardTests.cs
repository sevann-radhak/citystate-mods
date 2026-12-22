using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class GuardTests : IDisposable
    {
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private sealed class ThrowingCodec : ISaveCodec
        {
            public bool TryRead(byte[] data, out SaveHead head) => throw new InvalidOperationException("codec broken");
            public byte[] Rewrite(byte[] data, string saveName, long ticks) => throw new InvalidOperationException("codec broken");
        }

        [Fact]
        public void Run_returns_true_and_logs_nothing_for_a_good_step()
        {
            var logged = new List<string>();
            bool ran = false;
            bool ok = Guard.Run(() => ran = true, logged.Add);
            Assert.True(ok, "Guard.Run must return true when the step does not throw");
            Assert.True(ran, "Guard.Run must run the step");
            Assert.Empty(logged);
        }

        [Fact]
        public void Run_returns_false_and_logs_when_the_step_throws()
        {
            var logged = new List<string>();
            bool ok = Guard.Run(() => throw new InvalidOperationException("boom step"), logged.Add);
            Assert.False(ok, "Guard.Run must return false when the step throws");
            Assert.Single(logged);
            Assert.Contains("boom step", logged[0]);
        }

        [Fact]
        public void Run_returns_false_without_throwing_when_the_log_also_throws()
        {
            bool ok = true;
            var exception = Record.Exception(() =>
                ok = Guard.Run(() => throw new InvalidOperationException("boom"), s => throw new InvalidOperationException("log broken")));
            Assert.Null(exception);
            Assert.False(ok, "Guard.Run must return false when the step throws, even if the log throws");
        }

        [Fact]
        public void Saved_never_throws_when_the_codec_fails()
        {
            var options = world.Options();
            options.Codec = new ThrowingCodec();
            var core = new GuardCore(options);
            world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            var exception = Record.Exception(() =>
            {
                core.Start();
                core.Saved(world.SlotDir("Alpha", "autosave"), "1.2", new List<ModEntry>(), 0, false);
            });
            Assert.Null(exception);
            Assert.True(core.WaitIdle(30000), "the worker must finish even when the codec fails");
            core.Quit();
        }

        [Fact]
        public void Saved_makes_no_backup_when_the_store_is_disabled()
        {
            var core = world.NewCore();
            core.Start();
            core.Enabled = false;
            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
            Assert.Empty(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void A_second_game_process_is_passive_and_the_first_one_still_backs_up()
        {
            var first = world.NewCore();
            first.Start();
            var second = world.NewCore();
            second.Start();
            Assert.True(second.View.Passive, "a second copy of the game must be passive while the first holds .lock");

            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            second.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            Assert.True(second.WaitIdle(30000), "the passive copy must have no queue");
            Assert.Empty(world.BackupFolders("Alpha"));

            first.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(first);
            Assert.Single(world.BackupFolders("Alpha"));
        }

        [Fact]
        public void SetKeep_marks_the_backup_and_clears_the_mark()
        {
            var core = world.NewCore();
            core.Start();
            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);
            Assert.False(backup.Keep, "a new backup must not be kept by default");

            core.SetKeep(backup.Id, true);
            TestWorld.Idle(core);
            Assert.True(TestWorld.Newest(core, "Alpha").Keep, "SetKeep(true) must keep the backup");

            core.SetKeep(backup.Id, false);
            TestWorld.Idle(core);
            Assert.False(TestWorld.Newest(core, "Alpha").Keep, "SetKeep(false) must clear the mark");
        }

        [Fact]
        public void Quit_with_a_job_waiting_returns_within_a_few_seconds()
        {
            var core = world.NewCore();
            core.Start();
            core.Paused = true;
            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            var watch = Stopwatch.StartNew();
            core.Quit();
            watch.Stop();
            Assert.True(watch.ElapsedMilliseconds < 5000, "Quit took " + watch.ElapsedMilliseconds + " ms, the limit is about 1 s");
        }

        [Fact]
        public void Rescan_forgets_a_backup_folder_that_the_player_removed()
        {
            var core = world.NewCore();
            core.Start();
            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
            var backup = TestWorld.Newest(core, "Alpha");
            Assert.NotNull(backup);

            Directory.Delete(backup.Folder, true);
            core.Rescan();
            TestWorld.Idle(core);
            Assert.Empty(TestWorld.BackupsOf(core, "Alpha"));
        }

        [Fact]
        public void Start_returns_null_when_there_is_no_marker()
        {
            var core = world.NewCore();
            var opening = core.Start();
            Assert.Null(opening);
        }

        [Fact]
        public void Disk_limit_below_the_protected_backups_raises_LimitTooSmall_once()
        {
            var core = world.NewCore();
            core.Start();
            core.LimitBytes = 1;
            var slot = world.MakeSave("Alpha", "autosave", TestWorld.Ticks(2026, 12, 22, 7, 10, 33), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
            var events = TestWorld.Events(core);
            Assert.Equal(1, events.Count(e => e.Type == GuardEventType.LimitTooSmall));
        }
    }
}
