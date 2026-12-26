using System;
using System.Collections.Generic;
using System.Linq;

namespace SaveGuard.Core
{
    public static class Thinning
    {
        // maxPerCity: the option of the player, 0 for no maximum. It only removes more; it never saves a backup from the history rules.
        public static List<BackupInfo> ToDelete(IReadOnlyList<BackupInfo> city, Func<long, DateTime> toLocal, int maxPerCity = 0)
        {
            var keep = Protected(city);
            AddTop(keep, city, 5);
            AddTop(keep, city.Where(b => b.Kind == BackupKind.Opened), 3);
            AddNewestPer(keep, city, b => toLocal(b.SaveTicks), 12, local => new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0));
            AddNewestPer(keep, city, b => toLocal(b.SaveTicks), 14, local => local.Date);
            var delete = city.Where(b => !keep.Contains(b)).ToList();
            if (maxPerCity <= 0) return delete;

            // Backups that the player keeps (and backups without a data file) never go and do not count.
            var counted = city.Where(b => keep.Contains(b) && b.HasData && !b.Keep).ToList();
            if (counted.Count <= maxPerCity) return delete;
            var stay = new HashSet<BackupInfo>();
            foreach (var b in MostUsefulFirst(city, counted, toLocal))
            {
                if (stay.Count == maxPerCity) break;
                stay.Add(b);
            }
            delete.AddRange(counted.Where(b => !stay.Contains(b)));
            return delete;
        }

        // The order in which the maximum number keeps backups. A backup can come more than once.
        private static IEnumerable<BackupInfo> MostUsefulFirst(IReadOnlyList<BackupInfo> city, List<BackupInfo> counted,
            Func<long, DateTime> toLocal)
        {
            var newest = counted.OrderByDescending(b => b.Seq).ToList();
            yield return newest[0];
            var loaded = LastLoaded(city);
            if (loaded != null && counted.Contains(loaded)) yield return loaded;
            foreach (var b in newest.Take(3)) yield return b;
            var beforeChange = newest.FirstOrDefault(b => b.BeforeGame.Length > 0 || b.BeforeMods.Count > 0);
            if (beforeChange != null) yield return beforeChange;
            var replaced = newest.FirstOrDefault(b => b.Replaced.Length > 0);
            if (replaced != null) yield return replaced;
            foreach (var day in counted.GroupBy(b => toLocal(b.SaveTicks).Date).OrderByDescending(g => g.Key))
                yield return day.OrderByDescending(b => b.SaveTicks).First();
            foreach (var b in newest) yield return b;
        }

        private static BackupInfo LastLoaded(IEnumerable<BackupInfo> city)
        {
            return city.Where(b => b.LoadedTicks > b.FailedTicks).OrderByDescending(b => b.LoadedTicks).FirstOrDefault();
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
            var loaded = LastLoaded(city);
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
