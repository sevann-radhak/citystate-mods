using System.Collections.Generic;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class UpdateSweepTests
    {
        private const long GB = 1L << 30, Big = 100 * GB;

        private static SweepSlot Slot(string city, string name, long ticks, long size = 100, bool complete = true)
        {
            var slot = new SweepSlot { City = city, Slot = name, Ticks = ticks, Complete = complete };
            slot.Files.Add(new SlotFile { Rel = "core/misc.csm", Size = size, Time = ticks });
            return slot;
        }

        private static BackupInfo Backup(string id, string city, long ticks, string game = "2.0", long created = 0) =>
            new BackupInfo { Id = id, City = city, SaveTicks = ticks, Game = game, CreatedTicks = created, HasData = true, Seq = ticks };

        private static SweepPlan Plan(IEnumerable<SweepSlot> slots, long seen = 1000, long budget = Big, long free = Big,
            params BackupInfo[] backups) => UpdateSweep.Plan(slots, backups, seen, budget, free);

        [Theory]
        [InlineData("2.0", "2.1", true)]
        [InlineData("2.1", "2.0", true)]
        [InlineData("2.0", "2.0", false)]
        [InlineData("", "2.1", false)]
        [InlineData("2.0", "", false)]
        [InlineData(null, "2.1", false)]
        public void Due_only_when_two_known_versions_differ(string last, string now, bool due) =>
            Assert.Equal(due, UpdateSweep.Due(last, now));

        [Fact]
        public void Last_seen_is_the_stored_value_or_the_newest_backup_with_a_game()
        {
            var backups = new[] { Backup("a", "A", 1, "1.9", 10), Backup("b", "A", 2, "2.0", 20), Backup("c", "A", 3, "", 30) };
            Assert.Equal("2.0", UpdateSweep.LastSeen("", 0, backups, out long ticks));
            Assert.Equal(20, ticks);
            Assert.Equal("2.1", UpdateSweep.LastSeen("2.1", 99, backups, out ticks));
            Assert.Equal(99, ticks);
            Assert.Equal("", UpdateSweep.LastSeen(null, 0, new BackupInfo[0], out ticks));
            Assert.Equal(0, ticks);
        }

        [Fact]
        public void Takes_the_newest_complete_save_of_each_city()
        {
            var plan = Plan(new[]
            {
                Slot("A", "autosave", 500), Slot("A", "autosave_previous", 400), Slot("A", "half", 600, complete: false),
                Slot("B", "mine", 700), Slot("B", "unreadable", 0),
            });
            Assert.Equal(new[] { "B/mine", "A/autosave" }, plan.Copies.Select(c => c.City + "/" + c.Slot));
            Assert.All(plan.Copies, c => Assert.True(c.BeforeUpdate));
        }

        [Fact]
        public void A_city_without_a_usable_save_is_reported()
        {
            var plan = Plan(new[] { Slot("A", "x", 500, complete: false) });
            Assert.Empty(plan.Copies);
            Assert.Equal(new[] { "A" }, plan.Unusable);
        }

        [Fact]
        public void A_save_that_is_already_backed_up_is_only_marked()
        {
            var restored = Backup("r", "B", 1);
            restored.RestoredTicks.Add(600);
            var plan = Plan(new[] { Slot("a", "x", 500), Slot("B", "y", 600) }, backups: new[] { Backup("k", "A", 500), restored });
            Assert.Empty(plan.Copies);
            Assert.Equal(new[] { "r", "k" }, plan.MarkIds);
        }

        [Fact]
        public void A_save_after_the_last_run_is_copied_but_gets_no_label()
        {
            var plan = Plan(new[] { Slot("A", "x", 2000), Slot("B", "y", 2000) }, seen: 1000, backups: Backup("k", "B", 2000));
            Assert.False(Assert.Single(plan.Copies).BeforeUpdate);
            Assert.Empty(plan.MarkIds);
        }

        [Fact]
        public void The_budget_keeps_the_last_played_cities_and_smaller_ones_still_fit()
        {
            var plan = Plan(new[] { Slot("A", "x", 900, 60), Slot("B", "y", 800, 60), Slot("C", "z", 700, 30) }, budget: 100);
            Assert.Equal(new[] { "A", "C" }, plan.Copies.Select(c => c.City));
            Assert.Equal(new[] { "B" }, plan.NoSpace);
        }

        [Fact]
        public void A_negative_budget_copies_nothing_new()
        {
            var plan = Plan(new[] { Slot("A", "x", 900) }, budget: -1);
            Assert.Empty(plan.Copies);
            Assert.Equal(new[] { "A" }, plan.NoSpace);
        }

        [Fact]
        public void Unchanged_files_do_not_count_for_the_budget()
        {
            var slot = Slot("A", "x", 900, 50);
            slot.Files.Add(new SlotFile { Rel = "terrains/0.csm", Size = 1000, Time = 5 });
            var old = Backup("k", "A", 800);
            old.Files.Add(new FileEntry { Path = "terrains/0.csm", Size = 1000, Time = 5 });
            var plan = Plan(new[] { slot }, budget: 50, backups: old);
            Assert.Equal(50, Assert.Single(plan.Copies).NewBytes);
        }

        [Fact]
        public void One_gigabyte_of_the_drive_stays_free()
        {
            var plan = Plan(new[] { Slot("A", "x", 900, 60), Slot("B", "y", 800, 60) }, free: GB + 100);
            Assert.Equal(new[] { "A" }, plan.Copies.Select(c => c.City));
            Assert.Equal(new[] { "B" }, plan.NoDisk);
            Assert.Empty(plan.NoSpace);
        }
    }
}
