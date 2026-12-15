using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Counts the scans in a row in which a depot has buses and none in use, and writes the count to the snapshot.
    /// A bus in use, an empty depot or a lot that is no longer a depot starts the count again. Pure logic.
    /// </summary>
    public sealed class FleetIdleTracker
    {
        private readonly Dictionary<int, int> idle = new();

        /// <summary>Called once per scan, before the analysis.</summary>
        public void Fill(IEnumerable<BuildingSnapshot> buildings)
        {
            Dictionary<int, int> next = new();
            foreach (BuildingSnapshot b in buildings)
            {
                if (!b.IsFleet || b.FleetSize <= 0 || b.FleetInUse > 0)
                {
                    b.IdleScans = 0;
                    continue;
                }

                _ = idle.TryGetValue(b.LotIndex, out int previous);
                b.IdleScans = previous + 1;
                next[b.LotIndex] = b.IdleScans;
            }

            idle.Clear();
            foreach (KeyValuePair<int, int> pair in next)
            {
                idle[pair.Key] = pair.Value;
            }
        }

        public void Clear()
        {
            idle.Clear();
        }
    }
}
