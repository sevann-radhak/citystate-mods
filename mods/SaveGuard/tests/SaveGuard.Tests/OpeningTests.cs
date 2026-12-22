using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class OpeningTests : IDisposable
    {
        private static readonly long T1 = TestWorld.Ticks(2026, 12, 22, 7, 10, 33);
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static List<ModEntry> Mods(params ModEntry[] mods) => mods.ToList();

        private string SaveOfGammaCity()
        {
            return world.MakeSave("Gamma City", "autosave", T1, true);
        }

        private GuardCore StartWithOneBackup(string slot)
        {
            var core = world.NewCore();
            core.Start();
            core.Saved(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")), 0, false);
            TestWorld.Idle(core);
            return core;
        }

        [Fact]
        public void Opening_writes_the_marker_with_the_city_and_the_changes()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("beta", "Beta", "1.0")));
            TestWorld.Idle(core);
            Assert.True(File.Exists(world.Marker), "Opening must write the marker " + world.Marker);
            string text = File.ReadAllText(world.Marker);
            Assert.Contains("Gamma City", text);
            Assert.Contains("+ Beta 1.0", text);
            Assert.Contains("- Alpha", text);
        }

        [Fact]
        public void A_load_is_not_yet_good_before_60_seconds()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            core.Loaded(true);
            world.Utc = world.Utc.AddSeconds(59);
            core.Tick();
            TestWorld.Idle(core);
            Assert.True(File.Exists(world.Marker), "the marker must stay for the first 60 seconds of a load");
            Assert.Equal(0L, TestWorld.Newest(core, "Gamma City").LoadedTicks);
        }

        [Fact]
        public void A_load_is_good_after_60_seconds_and_the_marker_is_deleted()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            core.Loaded(true);
            world.Utc = world.Utc.AddSeconds(61);
            core.Tick();
            TestWorld.Idle(core);
            Assert.False(File.Exists(world.Marker), "the marker must be deleted after a good load");
            var backup = TestWorld.Newest(core, "Gamma City");
            Assert.True(backup.LoadedTicks > 0, "the backup of the save must get LoadedTicks");
            Assert.Equal(0L, backup.FailedTicks);
        }

        [Fact]
        public void A_good_load_is_confirmed_by_quit_and_survives_a_restart()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            core.Loaded(true);
            core.Quit();
            Assert.False(File.Exists(world.Marker), "a normal quit must confirm the good load and delete the marker");

            var again = world.NewCore();
            Assert.Null(again.Start());
            TestWorld.Idle(again);
            Assert.True(TestWorld.Newest(again, "Gamma City").LoadedTicks > 0, "LoadedTicks must be kept after a restart");
        }

        [Fact]
        public void A_failed_load_marks_the_backup_and_keeps_the_opening_for_the_message()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            core.Loaded(false);
            TestWorld.Idle(core);
            Assert.False(File.Exists(world.Marker), "a failed load must delete the marker");
            Assert.True(TestWorld.Newest(core, "Gamma City").FailedTicks > 0, "a failed load must set FailedTicks");
            Assert.NotNull(core.LastOpening);
            Assert.Equal("Gamma City", core.LastOpening.City);
            Assert.Equal(T1, core.LastOpening.Ticks);
        }

        [Fact]
        public void A_quit_during_a_load_keeps_the_marker()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            core.Quit();
            Assert.True(File.Exists(world.Marker), "a quit before the load is confirmed must keep the marker");
        }

        [Fact]
        public void A_crash_during_a_load_starts_safe_with_that_city()
        {
            string slot = SaveOfGammaCity();
            var core = StartWithOneBackup(slot);
            core.Opening(slot, "1.2", Mods(TestWorld.Mod("alpha", "Alpha", "1.0")));
            world.Crash(core);

            var next = world.NewCore();
            var opening = next.Start();
            Assert.NotNull(opening);
            Assert.Equal("Gamma City", opening.City);
            Assert.Equal(T1, opening.Ticks);
            next.NoOpening();
            Assert.False(File.Exists(world.Marker), "the first scene of the safe start must delete the marker");
            TestWorld.Idle(next);
            Assert.True(TestWorld.Newest(next, "Gamma City").FailedTicks > 0, "a crash during a load must set FailedTicks");
        }

        [Fact]
        public void An_unreadable_marker_starts_safe_without_a_city()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(world.Marker));
            File.WriteAllBytes(world.Marker, new byte[] { 0xFF, 0xFE, 0x00, 0x01, 0x7F });
            var core = world.NewCore();
            var opening = core.Start();
            Assert.NotNull(opening);
            Assert.Equal("", opening.City);
            core.NoOpening();
            Assert.False(File.Exists(world.Marker), "an unreadable marker must still be deleted");
        }
    }
}
