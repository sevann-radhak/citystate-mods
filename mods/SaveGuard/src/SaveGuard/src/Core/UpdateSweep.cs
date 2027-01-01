using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaveGuard.Core
{
    // The safety copy of every city after a game update (1.2.0). GuardCore.SafetyCopy reads the saves and calls Plan.
    // Pure logic: it cannot write or delete. The result only adds copies and labels.

    // One save folder in Saves\<City>, as the caller read it.
    public sealed class SweepSlot
    {
        public string City, Slot;
        public long Ticks;     // from saveInfo.csm; 0 or less: unreadable
        public bool Complete;  // Layout.SlotComplete
        public bool Unreadable;   // it has a saveInfo.csm, but the mod cannot read it
        public Func<List<SlotFile>> ReadFiles;   // null: no files
        private List<SlotFile> files;

        // Read at the first use.
        public List<SlotFile> Files
        {
            get { return files ?? (files = ReadFiles == null ? new List<SlotFile>() : ReadFiles()); }
        }
    }

    public sealed class SweepCopy
    {
        public string City, Slot;
        public long Ticks, NewBytes;
        public bool BeforeUpdate;  // the save is surely from before the update
    }

    public sealed class SweepPlan
    {
        public readonly List<SweepCopy> Copies = new List<SweepCopy>();
        public readonly List<string> MarkIds = new List<string>();   // backups that get "Before the game update"
        public readonly List<string> NoSpace = new List<string>();   // cities over the disk limit
        public readonly List<string> NoDisk = new List<string>();    // cities for which the drive has no room
        public readonly List<string> Unusable = new List<string>();  // cities without a complete, readable save
    }

    public static class UpdateSweep
    {
        // What the mod saw last: the stored values, or (1.1.x players have none) the newest backup that knows its game.
        // ticks is the last moment at which this version was surely in use.
        public static string LastSeen(string storedVersion, long storedTicks, IEnumerable<BackupInfo> backups, out long ticks)
        {
            if (!string.IsNullOrEmpty(storedVersion))
            {
                ticks = storedTicks;
                return storedVersion;
            }
            var newest = backups.Where(b => !string.IsNullOrEmpty(b.Game)).OrderByDescending(b => b.CreatedTicks).FirstOrDefault();
            ticks = newest == null ? 0 : newest.CreatedTicks;
            return newest == null ? "" : newest.Game;
        }

        // Any change counts, also back to an older branch. Unknown is not a change.
        public static bool Due(string lastVersion, string currentVersion)
        {
            return !string.IsNullOrEmpty(lastVersion) && !string.IsNullOrEmpty(currentVersion) && lastVersion != currentVersion;
        }

        // budgetBytes: room that new copies may use on top of the backups. freeBytes: free space of the backup drive.
        public static SweepPlan Plan(IEnumerable<SweepSlot> slots, IReadOnlyList<BackupInfo> backups, long lastSeenTicks,
            long budgetBytes, long freeBytes)
        {
            var plan = new SweepPlan();
            var cities = slots.GroupBy(s => s.City, StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    City = g.Key,
                    Newest = g.Where(s => s.Complete && s.Ticks > 0)
                        .OrderByDescending(s => s.Ticks).ThenBy(s => s.Slot, StringComparer.Ordinal).FirstOrDefault()
                })
                .OrderByDescending(c => c.Newest == null ? 0 : c.Newest.Ticks)
                .ThenBy(c => c.City, StringComparer.OrdinalIgnoreCase);

            // A copy can need the full size for a short time (no hard links): the reserve of the mod stays free.
            long freeRoom = freeBytes - Layout.ReserveBytes;
            long budget = budgetBytes;
            foreach (var city in cities)
            {
                var slot = city.Newest;
                if (slot == null)
                {
                    plan.Unusable.Add(city.City);
                    continue;
                }
                var own = backups.Where(b => Layout.SameCity(b.City, city.City)).ToList();
                bool before = slot.Ticks <= lastSeenTicks;
                var known = own.FirstOrDefault(b => b.SaveTicks == slot.Ticks || b.RestoredTicks.Contains(slot.Ticks));
                if (known != null)
                {
                    if (before && known.HasData) plan.MarkIds.Add(known.Id);
                    continue;
                }
                long size, added;
                try
                {
                    size = slot.Files.Sum(f => f.Size);
                    added = NewBytes(slot, own);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    plan.Unusable.Add(city.City);
                    slot.Unreadable = true;
                    continue;
                }
                if (size > freeRoom)
                {
                    plan.NoDisk.Add(city.City);
                    continue;
                }
                if (added > budget)
                {
                    plan.NoSpace.Add(city.City);
                    continue;
                }
                budget -= added;
                freeRoom -= size;
                plan.Copies.Add(new SweepCopy { City = city.City, Slot = slot.Slot, Ticks = slot.Ticks, NewBytes = added, BeforeUpdate = before });
            }
            return plan;
        }

        // Same rule as the backup job: a file with the path, size and write time of the newest backup is stored once.
        private static long NewBytes(SweepSlot slot, List<BackupInfo> own)
        {
            var newest = own.Where(b => b.HasData).OrderByDescending(b => b.Seq).FirstOrDefault();
            return slot.Files
                .Where(f => newest == null || !newest.Files.Any(e => e.Path == f.Rel && e.Size == f.Size && e.Time == f.Time))
                .Sum(f => f.Size);
        }
    }
}
