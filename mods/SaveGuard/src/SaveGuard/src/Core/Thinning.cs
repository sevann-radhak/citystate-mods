using System;
using System.Collections.Generic;
using System.Linq;

namespace SaveGuard.Core
{
    public static class Thinning
    {
        public static List<BackupInfo> ToDelete(IReadOnlyList<BackupInfo> city, Func<long, DateTime> toLocal)
        {
            var keep = Protected(city);
            AddTop(keep, city, 5);
            AddTop(keep, city.Where(b => b.Kind == BackupKind.Opened), 3);
            AddNewestPer(keep, city, b => toLocal(b.SaveTicks), 12, local => new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0));
            AddNewestPer(keep, city, b => toLocal(b.SaveTicks), 14, local => local.Date);
            return city.Where(b => !keep.Contains(b)).ToList();
        }

        public static BackupInfo NextForLimit(IEnumerable<IReadOnlyList<BackupInfo>> cities, long limitBytes, ISet<string> excludedIds)
        {
            var all = cities.ToList();
            long total = 0;
            foreach (var city in all) total += RealSize(city);
            if (total <= limitBytes) return null;

            BackupInfo oldest = null;
            foreach (var city in all)
            {
                var protectedSet = ProtectedFromLimit(city);
                foreach (var b in city)
                {
                    if (protectedSet.Contains(b) || excludedIds.Contains(b.Id)) continue;
                    if (oldest == null || b.SaveTicks < oldest.SaveTicks) oldest = b;
                }
            }
            return oldest;
        }

        // The size that stays when the limit has removed all that it can remove.
        public static long SmallestSize(IReadOnlyList<BackupInfo> city)
        {
            return RealSize(ProtectedFromLimit(city));
        }

        public static long RealSize(IEnumerable<BackupInfo> city)
        {
            var hashes = new HashSet<string>();
            long total = 0;
            foreach (var b in city)
            {
                if (!b.HasData || b.Files.Count == 0)
                {
                    total += b.SizeWithoutList;
                    continue;
                }
                foreach (var file in b.Files)
                {
                    if (hashes.Add(file.Hash)) total += file.Size;
                }
            }
            return total;
        }

        // Kept in every case: no data yet, marked Keep, the last one that loaded, and the newest before a game or mod change or a restore.
        private static HashSet<BackupInfo> Protected(IReadOnlyList<BackupInfo> city)
        {
            var set = new HashSet<BackupInfo>();
            foreach (var b in city)
            {
                if (!b.HasData || b.Keep) set.Add(b);
            }
            var loaded = city.Where(b => b.LoadedTicks > b.FailedTicks)
                .OrderByDescending(b => b.LoadedTicks).FirstOrDefault();
            if (loaded != null) set.Add(loaded);
            AddTop(set, city.Where(b => b.BeforeGame.Length > 0 || b.BeforeMods.Count > 0), 3);
            AddTop(set, city.Where(b => b.Replaced.Length > 0), 3);
            return set;
        }

        private static HashSet<BackupInfo> ProtectedFromLimit(IReadOnlyList<BackupInfo> city)
        {
            var set = Protected(city);
            AddTop(set, city, 3);
            return set;
        }

        private static void AddTop(ISet<BackupInfo> set, IEnumerable<BackupInfo> items, int count)
        {
            foreach (var b in items.OrderByDescending(x => x.Seq).Take(count)) set.Add(b);
        }

        private static void AddNewestPer(ISet<BackupInfo> set, IReadOnlyList<BackupInfo> city,
            Func<BackupInfo, DateTime> localOf, int count, Func<DateTime, DateTime> bucket)
        {
            var groups = city.GroupBy(b => bucket(localOf(b)))
                .OrderByDescending(g => g.Key)
                .Take(count);
            foreach (var group in groups)
            {
                set.Add(group.OrderByDescending(x => x.SaveTicks).First());
            }
        }
    }
}
