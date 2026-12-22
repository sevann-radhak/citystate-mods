using System;
using System.Collections.Generic;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class ThinningTests
    {
        // 12:45 local on 2026-12-22.
        private static readonly long Newest = TestWorld.Ticks(2026, 12, 22, 15, 45, 0);

        private static BackupInfo Make(long seq, long saveTicks, Action<BackupInfo> edit = null)
        {
            var b = new BackupInfo
            {
                Id = seq.ToString("D32"),
                City = "city",
                CityName = "City",
                SaveName = "",
                Slot = "autosave",
                Seq = seq,
                SaveTicks = saveTicks,
                CreatedTicks = saveTicks,
                Kind = BackupKind.Autosave,
                AutoSave = true,
                Game = "",
                Replaced = "",
                BeforeGame = "",
                ModsKnown = true,
                BeforeMods = new List<string>(),
                UnknownLines = new List<string>(),
                RestoredTicks = new List<long>(),
                Mods = new List<ModEntry>(),
                Files = new List<FileEntry>(),
                HasData = true,
                Folder = null,
            };
            if (edit != null) edit(b);
            return b;
        }

        // n backups, one a minute, seq 1 is the newest.
        private static List<BackupInfo> Scenario(int n, Func<long, Action<BackupInfo>> marks = null)
        {
            var list = new List<BackupInfo>();
            for (int seq = 1; seq <= n; seq++)
                list.Add(Make(seq, Newest - (seq - 1) * TimeSpan.TicksPerMinute, marks == null ? null : marks(seq)));
            return list;
        }

        private static List<long> Seqs(IEnumerable<BackupInfo> list) => list.Select(b => b.Seq).OrderBy(s => s).ToList();

        private static List<long> Range(long from, long to) => Enumerable.Range((int)from, (int)(to - from + 1)).Select(i => (long)i).ToList();

        private static List<long> Deleted(List<BackupInfo> city) =>
            Seqs(Thinning.ToDelete(city, TestWorld.Local));

        [Fact]
        public void Thinning_keeps_backups_with_keep_flag_or_without_data_file()
        {
            var city = Scenario(30, seq =>
            {
                if (seq == 2) return b => b.Keep = true;
                if (seq == 3) return b => b.HasData = false;
                return null;
            });
            var deleted = Deleted(city);
            Assert.DoesNotContain(2L, deleted);
            Assert.DoesNotContain(3L, deleted);
            Assert.Equal(Range(4, 25), deleted);
        }

        [Fact]
        public void Thinning_keeps_the_five_highest_seq_even_when_they_are_old()
        {
            var city = Scenario(30);
            Assert.Equal(Range(2, 25), Deleted(city));
        }

        [Fact]
        public void Thinning_keeps_only_the_best_good_load_and_ignores_failed_loads()
        {
            var city = Scenario(30, seq =>
            {
                if (seq == 10) return b => { b.LoadedTicks = 500; b.FailedTicks = 100; };
                if (seq == 11) return b => { b.LoadedTicks = 900; b.FailedTicks = 0; };
                if (seq == 12) return b => { b.LoadedTicks = 2000; b.FailedTicks = 3000; };
                return null;
            });
            var deleted = Deleted(city);
            Assert.DoesNotContain(11L, deleted);
            Assert.Contains(10L, deleted);
            Assert.Contains(12L, deleted);
        }

        [Fact]
        public void Thinning_keeps_the_three_newest_backups_marked_before_game_or_mods()
        {
            var city = Scenario(30, seq =>
            {
                if (seq == 5) return b => b.BeforeGame = "1.1";
                if (seq == 6) return b => b.BeforeMods.Add("+ Beta 1.0");
                if (seq == 7) return b => b.BeforeGame = "1.2";
                if (seq == 8) return b => b.BeforeMods.Add("- Alpha");
                return null;
            });
            var deleted = Deleted(city);
            Assert.Contains(5L, deleted);
            Assert.DoesNotContain(6L, deleted);
            Assert.DoesNotContain(7L, deleted);
            Assert.DoesNotContain(8L, deleted);
        }

        [Fact]
        public void Thinning_keeps_the_three_newest_backups_marked_as_replaced()
        {
            var city = Scenario(30, seq =>
            {
                if (seq == 10) return b => b.Replaced = "restore";
                if (seq == 11) return b => b.Replaced = "older";
                if (seq == 12) return b => b.Replaced = "newCity";
                if (seq == 13) return b => b.Replaced = "restore";
                return null;
            });
            var deleted = Deleted(city);
            Assert.Contains(10L, deleted);
            Assert.DoesNotContain(11L, deleted);
            Assert.DoesNotContain(12L, deleted);
            Assert.DoesNotContain(13L, deleted);
        }

        [Fact]
        public void Thinning_keeps_the_three_newest_opened_backups()
        {
            var city = Scenario(30, seq => seq >= 14 && seq <= 17 ? (Action<BackupInfo>)(b => b.Kind = BackupKind.Opened) : null);
            var deleted = Deleted(city);
            Assert.Contains(14L, deleted);
            Assert.DoesNotContain(15L, deleted);
            Assert.DoesNotContain(16L, deleted);
            Assert.DoesNotContain(17L, deleted);
        }

        [Fact]
        public void Thinning_keeps_the_newest_backup_of_each_of_the_12_newest_hours()
        {
            var city = new List<BackupInfo>();
            long dayStart = TestWorld.Ticks(2026, 12, 22, 3, 0, 0);
            for (int h = 0; h < 14; h++)
            {
                city.Add(Make(2 * h + 1, dayStart + h * TimeSpan.TicksPerHour + 10 * TimeSpan.TicksPerMinute));
                city.Add(Make(2 * h + 2, dayStart + h * TimeSpan.TicksPerHour + 50 * TimeSpan.TicksPerMinute));
            }
            var deleted = Deleted(city);
            Assert.Contains(1L, deleted);
            Assert.Contains(2L, deleted);
            Assert.Contains(3L, deleted);
            Assert.Contains(4L, deleted);
            for (int h = 2; h < 14; h++)
                Assert.DoesNotContain(2L * h + 2, deleted);
        }

        [Fact]
        public void Thinning_keeps_the_newest_backup_of_each_of_the_14_newest_days()
        {
            var city = new List<BackupInfo>();
            for (int day = 0; day < 16; day++)
                city.Add(Make(day + 1, TestWorld.Ticks(2026, 12, 1 + day, 15, 0, 0)));
            Assert.Equal(new List<long> { 1, 2 }, Deleted(city));
        }

        [Fact]
        public void Thinning_after_20_days_of_play_keeps_the_14_newest_days()
        {
            var city = new List<BackupInfo>();
            for (int day = 0; day < 20; day++)
                city.Add(Make(day + 1, TestWorld.Ticks(2026, 12, 1 + day, 15, 0, 0)));
            Assert.Equal(Range(1, 6), Deleted(city));
        }

        [Fact]
        public void Thinning_counts_only_days_with_backups_after_a_long_break()
        {
            var city = new List<BackupInfo>();
            for (int i = 0; i < 14; i++)
                city.Add(Make(i + 1, new DateTime(2026, 11, 1, 15, 0, 0, DateTimeKind.Utc).AddDays(i * 3).Ticks));
            Assert.Empty(Deleted(city));
        }

        [Fact]
        public void Thinning_works_the_same_for_dates_in_the_future()
        {
            var city = new List<BackupInfo>();
            for (int day = 0; day < 20; day++)
                city.Add(Make(day + 1, TestWorld.Ticks(2030, 1, 1 + day, 15, 0, 0)));
            Assert.Equal(Range(1, 6), Deleted(city));
        }

        [Fact]
        public void RealSize_counts_each_different_hash_once()
        {
            var city = new List<BackupInfo>
            {
                Make(1, Newest, b => b.Files.Add(new FileEntry { Path = "a", Hash = "h1", Size = 10 })),
                Make(2, Newest - 1, b =>
                {
                    b.Files.Add(new FileEntry { Path = "a", Hash = "h1", Size = 10 });
                    b.Files.Add(new FileEntry { Path = "b", Hash = "h2", Size = 5 });
                }),
            };
            Assert.Equal(15L, Thinning.RealSize(city));
        }

        [Fact]
        public void RealSize_uses_size_without_list_when_there_is_no_file_list()
        {
            var city = new List<BackupInfo> { Make(1, Newest, b => b.SizeWithoutList = 700) };
            Assert.Equal(700L, Thinning.RealSize(city));
        }

        [Fact]
        public void NextForLimit_is_null_when_the_total_is_under_the_limit()
        {
            var city = new List<IReadOnlyList<BackupInfo>> { new List<BackupInfo> { Make(1, Newest, b => b.Files.Add(new FileEntry { Hash = "h", Size = 100 })) } };
            Assert.Null(Thinning.NextForLimit(city, 1000, new HashSet<string>()));
        }

        [Fact]
        public void NextForLimit_returns_the_oldest_unprotected_backup_of_any_city()
        {
            var cityA = Scenario(30, seq => b => b.Files.Add(new FileEntry { Hash = "a" + seq, Size = 100 }));
            var cityB = new List<BackupInfo>();
            cityB.Add(Make(1, Newest - 10 * TimeSpan.TicksPerDay, b => { b.City = "cityB"; b.Files.Add(new FileEntry { Hash = "b1", Size = 100 }); }));
            for (int seq = 2; seq <= 4; seq++)
            {
                long s = seq;
                cityB.Add(Make(s, Newest - (s - 1) * TimeSpan.TicksPerHour, b => { b.City = "cityB"; b.Files.Add(new FileEntry { Hash = "b" + s, Size = 100 }); }));
            }
            var result = Thinning.NextForLimit(new IReadOnlyList<BackupInfo>[] { cityA, cityB }, 100, new HashSet<string>());
            Assert.NotNull(result);
            Assert.Equal("cityB", result.City);
            Assert.Equal(1L, result.Seq);
        }

        [Fact]
        public void NextForLimit_never_returns_a_protected_backup()
        {
            var city = Scenario(30, seq => b => b.Files.Add(new FileEntry { Hash = "h" + seq, Size = 100 }));
            city.First(b => b.Seq == 27).Keep = true;
            city.First(b => b.Seq == 26).Replaced = "restore";
            city.First(b => b.Seq == 25).BeforeGame = "1.3";
            var result = Thinning.NextForLimit(new IReadOnlyList<BackupInfo>[] { city }, 100, new HashSet<string>());
            Assert.NotNull(result);
            Assert.Equal(24L, result.Seq);
        }

        [Fact]
        public void NextForLimit_skips_excluded_ids()
        {
            var city = Scenario(30, seq => b => b.Files.Add(new FileEntry { Hash = "h" + seq, Size = 100 }));
            city.First(b => b.Seq == 27).Keep = true;
            var excluded = new HashSet<string> { city.First(b => b.Seq == 26).Id };
            var result = Thinning.NextForLimit(new IReadOnlyList<BackupInfo>[] { city }, 100, excluded);
            Assert.NotNull(result);
            Assert.Equal(25L, result.Seq);
        }

        [Fact]
        public void NextForLimit_is_null_when_everything_left_is_protected()
        {
            var city = Scenario(3, seq => b => b.Files.Add(new FileEntry { Hash = "h" + seq, Size = 100 }));
            Assert.Null(Thinning.NextForLimit(new IReadOnlyList<BackupInfo>[] { city }, 1, new HashSet<string>()));
        }

        [Fact]
        public void Clone_shares_mods_and_files_and_copies_the_other_fields()
        {
            var original = Make(1, Newest, b => b.Files.Add(new FileEntry { Hash = "h", Size = 1 }));
            var clone = original.Clone();
            Assert.Same(original.Files, clone.Files);
            Assert.Same(original.Mods, clone.Mods);
            Assert.Equal(original.Seq, clone.Seq);
            clone.Keep = true;
            Assert.False(original.Keep, "changing the clone must not change the original");
        }
    }
}
