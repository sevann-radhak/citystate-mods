using System.Collections.Generic;
using System.Linq;

namespace SaveGuard.Core
{
    // Everything the main thread and the worker share. All access happens under Lock.
    internal sealed class SharedState
    {
        public readonly object Lock = new object();
        public readonly List<BackupInfo> Backups = new List<BackupInfo>();
        public readonly List<BackupInfo> Jobs = new List<BackupInfo>();
        public readonly Queue<GuardEvent> Events = new Queue<GuardEvent>();
        public bool Ready, Passive, Restoring, Failed;
        public string RestoringId;
        public GuardView View = new GuardView();
        public int ViewVersion;

        public void Emit(GuardEventType type, string city, string detail)
        {
            lock (Lock)
            {
                Events.Enqueue(new GuardEvent { Type = type, City = city ?? "", Detail = detail ?? "" });
            }
        }

        // The sizes are counted outside the lock: with many backups this takes some milliseconds.
        public void PublishView()
        {
            List<BackupInfo> copies;
            lock (Lock)
            {
                copies = Backups.Select(b => b.Clone()).ToList();
            }

            var cities = new List<CityView>();
            long total = 0;
            foreach (var group in copies.GroupBy(b => b.City, System.StringComparer.OrdinalIgnoreCase))
            {
                var list = group.OrderByDescending(b => b.SaveTicks).ToArray();
                long size = Thinning.RealSize(list);
                total += size;
                cities.Add(new CityView { City = list[0].City, CityName = list[0].CityName, RealSize = size, Backups = list });
            }
            cities.Sort((a, b) => b.Backups[0].SaveTicks.CompareTo(a.Backups[0].SaveTicks));

            lock (Lock)
            {
                SetView(cities.ToArray(), total);
            }
        }

        // Main thread: only the counters changed, the lists stay.
        public void PublishCounters()
        {
            lock (Lock)
            {
                SetView(View.Cities, View.TotalSize);
            }
        }

        private void SetView(CityView[] cities, long total)
        {
            View = new GuardView
            {
                Cities = cities,
                TotalSize = total,
                Ready = Ready,
                Passive = Passive,
                Failed = Failed,
                Jobs = Jobs.Count + (Restoring ? 1 : 0),
            };
            ViewVersion++;
        }
    }
}
