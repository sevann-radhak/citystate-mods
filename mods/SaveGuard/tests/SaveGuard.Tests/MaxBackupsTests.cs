using System;
using System.Collections.Generic;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // The optional maximum number of backups of each city.
    public class MaxBackupsTests : IDisposable
    {
        private readonly TestWorld world = new TestWorld();

        public void Dispose() => world.Dispose();

        private static readonly long Newest = TestWorld.Ticks(2026, 12, 22, 15, 45, 0);

        private static BackupInfo Make(long seq, long saveTicks, Action<BackupInfo> edit = null)
        {
            var b = new BackupInfo { Id = seq.ToString("D32"), City = "city", Seq = seq, SaveTicks = saveTicks, Kind = BackupKind.Autosave };
            if (edit != null) edit(b);
            return b;
        }

        // One backup a minute, a higher seq is newer.
        private static List<BackupInfo> Minutes(int n, Func<long, Action<BackupInfo>> marks = null)
        {
            var list = new List<BackupInfo>();
            for (int seq = 1; seq <= n; seq++)
                list.Add(Make(seq, Newest - (n - seq) * TimeSpan.TicksPerMinute, marks == null ? null : marks(seq)));
            return list;
        }

        private static List<long> Left(List<BackupInfo> city, int max)
        {
            var gone = Thinning.ToDelete(city, TestWorld.Local, max);
            Assert.Equal(gone.Count, gone.Distinct().Count());
            return city.Where(b => !gone.Contains(b)).Select(b => b.Seq).OrderBy(s => s).ToList();
        }

        // A history with everything that the rules of 1.0.1 look at.
        private static List<BackupInfo> Mixed()
        {
            var city = new List<BackupInfo>();
            for (int i = 1; i <= 60; i++)
            {
                city.Add(Make(i, TestWorld.Ticks(2026, 11, 1, 15, 0, 0) + (i / 3) * TimeSpan.TicksPerDay + i * TimeSpan.TicksPerMinute, b =>
                {
                    if (i == 4) b.Keep = true;
                    if (i == 7) b.HasData = false;
                    if (i == 9) b.LoadedTicks = 100;
                    if (i == 11) b.BeforeGame = "1.2";
                    if (i == 13) b.BeforeMods.Add("+ Alpha");
                    if (i == 15) b.Replaced = "restore";
                    if (i % 17 == 0) b.Kind = BackupKind.Opened;
                }));
            }
            return city;
        }

        [Fact]
        public void Option_off_gives_the_same_result_as_version_1_0_1()
        {
            var city = Mixed();
            var off = Thinning.ToDelete(city, TestWorld.Local, 0).Select(b => b.Seq).ToList();
            Assert.Equal(off, Thinning.ToDelete(city, TestWorld.Local).Select(b => b.Seq).ToList());
            // Recorded with the code of 1.0.1 for this history.
            Assert.Equal(Version101, off.OrderBy(s => s).ToList());
        }

        private static readonly List<long> Version101 = new List<long>
        {
            1, 2, 3, 5, 6, 8, 10, 12, 14, 16, 18, 19, 20, 21, 22, 24, 25, 27, 28, 30, 31, 33, 36, 37, 39, 40, 42, 43, 45, 46, 48, 49, 52, 54, 55,
        };

        [Fact]
        public void Kept_backups_and_backups_without_data_are_never_deleted_and_do_not_count()
        {
            var city = Minutes(20, seq =>
            {
                if (seq <= 6) return b => b.Keep = true;
                if (seq == 7) return b => b.HasData = false;
                return null;
            });
            var left = Left(city, 3);
            Assert.Equal(new List<long> { 1, 2, 3, 4, 5, 6, 7, 18, 19, 20 }, left);
        }

        [Fact]
        public void A_number_smaller_than_the_existing_copies_keeps_that_number()
        {
            Assert.Equal(new List<long> { 16, 17, 18, 19, 20 }, Left(Minutes(20), 5));
        }

        [Fact]
        public void A_number_bigger_than_the_history_changes_nothing()
        {
            var city = Mixed();
            var off = Thinning.ToDelete(city, TestWorld.Local).Select(b => b.Seq).ToList();
            Assert.Equal(off, Thinning.ToDelete(city, TestWorld.Local, 50).Select(b => b.Seq).ToList());
        }

        [Fact]
        public void The_maximum_never_saves_a_backup_that_the_history_rules_remove()
        {
            var city = Mixed();
            var off = Thinning.ToDelete(city, TestWorld.Local);
            foreach (int max in new[] { 3, 5, 10, 25 })
                Assert.Subset(new HashSet<BackupInfo>(Thinning.ToDelete(city, TestWorld.Local, max)), new HashSet<BackupInfo>(off));
        }

        [Fact]
        public void With_the_smallest_number_the_newest_and_the_last_good_load_stay()
        {
            var city = Minutes(20, seq => seq == 2 ? (Action<BackupInfo>)(b => b.LoadedTicks = 500) : null);
            Assert.Equal(new List<long> { 2, 19, 20 }, Left(city, 3));
        }

        [Fact]
        public void The_marks_before_a_change_stay_before_ordinary_backups()
        {
            var city = Minutes(20, seq =>
            {
                if (seq == 5) return b => b.BeforeGame = "1.2";
                if (seq == 6) return b => b.Replaced = "restore";
                return null;
            });
            Assert.Equal(new List<long> { 5, 6, 18, 19, 20 }, Left(city, 5));
        }

        [Fact]
        public void The_maximum_keeps_older_days_before_more_backups_of_today()
        {
            var city = new List<BackupInfo>();
            long seq = 0;
            for (int day = 0; day < 4; day++)
                for (int i = 0; i < 5; i++)
                    city.Add(Make(++seq, TestWorld.Ticks(2026, 12, 10 + day, 15, i, 0)));
            // 20, 19, 18: the three newest. 15, 10, 5: the last backup of each older day.
            Assert.Equal(new List<long> { 5, 10, 15, 18, 19, 20 }, Left(city, 6));
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(-4, 3)]
        [InlineData(1, 3)]
        [InlineData(7, 7)]
        [InlineData(999, 50)]
        public void The_number_from_the_settings_stays_in_its_range(int read, int count)
        {
            Assert.Equal(count, LimitRules.Count(read));
        }

        [Fact]
        public void The_core_applies_the_maximum_to_each_city_at_its_next_backup()
        {
            var core = world.NewCore();
            core.Start();
            for (int i = 0; i < 5; i++) Save(core, "Alpha", i);
            for (int i = 0; i < 5; i++) Save(core, "Beta", i);
            Assert.Equal(5, TestWorld.BackupsOf(core, "Alpha").Count);

            core.MaxPerCity = 3;
            // Nothing goes until the city has a new backup.
            Assert.Equal(5, world.BackupFolders("Alpha").Length);
            var oldest = TestWorld.BackupsOf(core, "Alpha").OrderBy(b => b.Seq).First();
            core.SetKeep(oldest.Id, true);
            TestWorld.Idle(core);
            Save(core, "Alpha", 5);

            Assert.Equal(4, world.BackupFolders("Alpha").Length);     // 3 and the kept one
            Assert.Contains(TestWorld.BackupsOf(core, "Alpha"), b => b.Id == oldest.Id);
            Assert.Equal(5, world.BackupFolders("Beta").Length);
        }

        private void Save(GuardCore core, string city, int i)
        {
            string slot = world.MakeSave(city, "autosave" + i, TestWorld.Ticks(2026, 12, 22, 7, i, 0), true);
            core.Saved(slot, "1.2", new List<ModEntry>(), 0, false);
            TestWorld.Idle(core);
        }
    }
}
