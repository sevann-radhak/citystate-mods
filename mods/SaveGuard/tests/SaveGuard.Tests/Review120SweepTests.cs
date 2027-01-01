using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // The safety copy of 1.2.0 when something goes wrong, and the file that holds the last game version.
    public class Review120SweepTests : IDisposable
    {
        private const long OneGb = 1024L * 1024 * 1024;
        private static readonly List<ModEntry> NoMods = new List<ModEntry>();
        private static readonly long T0 = TestWorld.Ticks(2026, 12, 20, 6, 0, 0);
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 21, 6, 0, 0);
        private static readonly long T2 = TestWorld.Ticks(2026, 12, 22, 7, 0, 0);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private GuardCore Start(int batch = 1500)
        {
            var core = world.NewCore();
            core.SweepBatchMilliseconds = batch;
            core.Start();
            TestWorld.Idle(core);
            return core;
        }

        private string Seen => Path.Combine(world.DataRoot, "game.txt");

        [Fact]
        public void The_cities_that_do_not_fit_in_the_first_batch_follow_one_in_each_tick()
        {
            foreach (var city in new[] { "Alpha", "Beta", "Gamma" }) world.MakeSave(city, "autosave", T1, true);
            var core = Start(0);

            var result = core.SafetyCopy("1.2", "1.1", T2, true);
            Assert.Equal(1, result.Copies);
            Assert.False(result.Done);
            Assert.False(result.Stored, "the version is stored only after the last city");
            core.Tick();
            Assert.Equal(2, result.Copies);
            core.Tick();
            TestWorld.Idle(core);

            Assert.True(result.Done);
            Assert.True(result.Stored);
            Assert.Equal(3, core.View.Cities.Length);
            Assert.All(core.View.Cities, c => Assert.Equal("1.2", Assert.Single(c.Backups).BeforeGame));
        }

        [Fact]
        public void When_the_game_closes_halfway_the_next_start_copies_the_rest()
        {
            foreach (var city in new[] { "Alpha", "Beta", "Gamma" }) world.MakeSave(city, "autosave", T1, true);
            var before = TestWorld.Tree(world.Saves);
            var seen = new SeenGame { Game = "1.1", Ticks = T2 };
            var first = Start(0);
            first.Paused = true;   // not even the first copy is finished
            var half = first.SafetyCopy("1.2", seen.Game, seen.Ticks, true);
            Assert.False(half.Done);
            first.Quit();

            var second = Start();
            var rest = second.SafetyCopy("1.2", seen.Game, seen.Ticks, true);
            TestWorld.Idle(second);

            Assert.Equal(2, rest.Copies);
            Assert.True(seen.Apply("1.2", rest));
            Assert.Equal("1.2", seen.Game);
            Assert.Equal(3, second.View.Cities.Length);
            Assert.All(second.View.Cities, c => Assert.Equal("1.2", Assert.Single(c.Backups).BeforeGame));
            Assert.Equal("", TestWorld.DescribeDiff(before, TestWorld.Tree(world.Saves)));
            Assert.Empty(Directory.GetDirectories(Path.Combine(world.Backups, ".staging")));
        }

        [Fact]
        public void A_full_drive_and_a_reached_limit_are_different_answers()
        {
            world.MakeSave("Alpha", "autosave", T1, true);
            var core = Start();

            world.FreeBytes = OneGb;
            var disk = core.BackupAll();
            world.FreeBytes = 100 * OneGb;
            core.LimitBytes = -OneGb;
            var limit = core.BackupAll();

            Assert.Equal(new[] { "Alpha" }, disk.NoDisk);
            Assert.Empty(disk.NoSpace);
            Assert.Equal(new[] { "Alpha" }, limit.NoSpace);
            Assert.Empty(limit.NoDisk);
        }

        [Fact]
        public void The_drive_gets_full_between_two_cities()
        {
            foreach (var city in new[] { "Alpha", "Beta" }) world.MakeSave(city, "autosave", T1, true);
            var before = TestWorld.Tree(world.Saves);
            var core = Start();
            int looks = 0;
            world.FreeNow = () => ++looks <= 2 ? 100 * OneGb : OneGb;   // the plan and the first city

            var result = core.SafetyCopy("1.2", "1.1", T2, true);
            TestWorld.Idle(core);

            Assert.Equal(1, result.Copies);
            Assert.Single(result.NoDisk);
            Assert.True(result.Stored);
            Assert.Single(core.View.Cities);
            Assert.Equal("", TestWorld.DescribeDiff(before, TestWorld.Tree(world.Saves)));
        }

        [Fact]
        public void Only_the_files_of_the_save_that_is_copied_are_listed()
        {
            int lists = 0;
            Func<string, long, SweepSlot> slot = (name, ticks) => new SweepSlot
            {
                City = "Alpha", Slot = name, Ticks = ticks, Complete = true,
                ReadFiles = () => { lists++; return new List<SlotFile> { new SlotFile { Rel = "a", Size = 1, Time = 1 } }; },
            };
            var plan = UpdateSweep.Plan(new[] { slot("a", 1), slot("b", 3), slot("c", 2) }, new BackupInfo[0], 9, OneGb, 9 * OneGb);

            Assert.Equal("b", Assert.Single(plan.Copies).Slot);
            Assert.Equal(1, lists);
        }

        [Fact]
        public void A_save_folder_that_cannot_be_listed_does_not_stop_the_other_cities()
        {
            var bad = new SweepSlot { City = "Alpha", Slot = "a", Ticks = 5, Complete = true, ReadFiles = () => throw new IOException("in use") };
            var good = new SweepSlot { City = "Beta", Slot = "a", Ticks = 4, Complete = true };
            var plan = UpdateSweep.Plan(new[] { bad, good }, new BackupInfo[0], 9, OneGb, 9 * OneGb);

            Assert.Equal(new[] { "Alpha" }, plan.Unusable);
            Assert.True(bad.Unreadable);
            Assert.Equal("Beta", Assert.Single(plan.Copies).City);
        }

        // SG-7
        [Fact]
        public void A_city_that_always_fails_is_tried_at_three_starts_and_then_the_version_is_stored()
        {
            var seen = new SeenGame { Game = "1.1", Ticks = T1 };
            var failed = new SweepResult { Ran = true, Done = true, Failed = true, Ticks = T2 };

            Assert.True(seen.Apply("1.2", failed));
            Assert.True(seen.Apply("1.2", failed));
            Assert.Equal("1.1", seen.Game);
            Assert.Equal(T1, seen.Ticks);
            Assert.False(seen.Saved("1.2", T2), "a save of the new version does not hide that a copy is still due");
            Assert.True(seen.Apply("1.2", failed));
            Assert.Equal("1.2", seen.Game);
            Assert.Equal(T2, seen.Ticks);
            Assert.Equal(0, seen.Tries);
        }

        [Fact]
        public void The_last_game_version_survives_a_restart_and_a_damaged_file_means_unknown()
        {
            Assert.Equal("", SeenGame.Read(Seen).Game);
            new SeenGame { Game = "0.9.1 b=2", Ticks = T2, Tries = 1 }.Write(Seen);
            var read = SeenGame.Read(Seen);
            Assert.Equal("0.9.1 b=2", read.Game);
            Assert.Equal(T2, read.Ticks);
            Assert.Equal(1, read.Tries);

            File.WriteAllBytes(Seen, new byte[64]);
            Assert.Equal("", SeenGame.Read(Seen).Game);
        }

        [Fact]
        public void A_save_of_the_same_version_moves_the_moment_forward_only()
        {
            var seen = new SeenGame { Game = "1.2", Ticks = T1 };
            Assert.True(seen.Saved("1.2", T2));
            Assert.Equal(T2, seen.Ticks);
            Assert.False(seen.Saved("1.2", T1));
            Assert.False(seen.Saved("1.3", T2 + 1));
            Assert.False(seen.Saved("", T2 + 1));
            Assert.Equal(T2, seen.Ticks);
        }

        [Fact]
        public void Backups_turned_off_halfway_stop_the_copy_and_the_version_is_not_stored()
        {
            foreach (var city in new[] { "Alpha", "Beta" }) world.MakeSave(city, "autosave", T1, true);
            var core = Start(0);
            var result = core.SafetyCopy("1.2", "1.1", T2, true);
            core.Enabled = false;
            core.Tick();
            TestWorld.Idle(core);

            Assert.True(result.Done);
            Assert.False(result.Stored);
            Assert.Equal(1, result.Copies);
        }

        [Fact]
        public void The_second_window_tells_it_once_and_a_first_window_that_stays_keeps_the_lock()
        {
            world.MakeSave("Alpha", "autosave", T1, true);
            var first = Start();
            var second = Start();
            Assert.Equal(1, TestWorld.Events(second).Count(e => e.Type == GuardEventType.SecondWindow));

            world.Utc = world.Utc.AddSeconds(30);
            second.Tick();

            Assert.True(second.View.Passive);
            Assert.Empty(TestWorld.Events(second));
            Assert.True(first.Active);
            Assert.False(second.Active);
        }

        // The other window crashed during a load. This window must not count that marker as its own.
        [Fact]
        public void The_window_that_takes_over_leaves_the_loading_marker_for_the_next_start()
        {
            string slot = world.MakeSave("Alpha", "autosave", T1, true);
            var first = Start();
            var second = Start();
            first.Opening(slot, "1.1", NoMods);
            world.Crash(first);

            world.Utc = world.Utc.AddSeconds(30);
            second.Tick();
            Assert.True(second.Active);
            Assert.Null(second.LastOpening);
            Assert.True(File.Exists(world.Marker));
            second.Quit();

            var third = world.NewCore();
            Assert.Equal("Alpha", third.Start().City);
        }
    }
}
