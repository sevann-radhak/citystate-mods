using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CityAdvisor.src.Core.Coverage
{
    /// <summary>
    /// The lots that need each service, in lot order, built once per list of lots (1.2.1 E3): the planners ask for the need of a
    /// service many times per scan, and each ask was a linear search over every lot. A lot appears under a service when it has a
    /// need for it (its users may be 0: the caller checks). The index is cached for a list instance, so the list must not change
    /// after its first use (the lot needs of a scan never do). Thread safe.
    /// </summary>
    public sealed class NeedIndex
    {
        private static readonly ConditionalWeakTable<IReadOnlyList<LotNeedSnapshot>, NeedIndex> Cache = new();
        private static readonly int ServiceCount = Enum.GetValues(typeof(CoverageService)).Length;

        private readonly LotNeedSnapshot[][] lots;
        private readonly ServiceNeed[][] needs;
        private readonly int[] counts;
        private readonly int sourceCount;

        private NeedIndex(IReadOnlyList<LotNeedSnapshot> source)
        {
            sourceCount = source.Count;
            lots = new LotNeedSnapshot[ServiceCount][];
            needs = new ServiceNeed[ServiceCount][];
            counts = new int[ServiceCount];
            for (int s = 0; s < ServiceCount; s++)
            {
                lots[s] = new LotNeedSnapshot[16];
                needs[s] = new ServiceNeed[16];
            }

            for (int i = 0; i < source.Count; i++)
            {
                LotNeedSnapshot lot = source[i];
                IReadOnlyList<ServiceNeed> list = lot.Needs;
                for (int n = 0; n < list.Count; n++)
                {
                    ServiceNeed need = list[n];
                    if (IsRepeat(list, n))
                    {
                        continue;   // NeedFor gives the first need of a service
                    }

                    int s = (int)need.Service;
                    if (counts[s] == lots[s].Length)
                    {
                        Array.Resize(ref lots[s], counts[s] * 2);
                        Array.Resize(ref needs[s], counts[s] * 2);
                    }
                    lots[s][counts[s]] = lot;
                    needs[s][counts[s]] = need;
                    counts[s]++;
                }
            }
        }

        private static bool IsRepeat(IReadOnlyList<ServiceNeed> list, int n)
        {
            for (int p = 0; p < n; p++)
            {
                if (list[p].Service == list[n].Service)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The index of a list of lots: built on the first call and kept while the list lives.</summary>
        public static NeedIndex For(IReadOnlyList<LotNeedSnapshot> source)
        {
            NeedIndex found = Cache.GetValue(source, s => new NeedIndex(s));
            return found.sourceCount == source.Count ? found : new NeedIndex(source);   // the list changed: do not trust the cache
        }

        /// <summary>The index when it was built for this list already. Null otherwise (a short-lived list is not worth indexing).</summary>
        public static NeedIndex Peek(IEnumerable<LotNeedSnapshot> source)
        {
            return source is IReadOnlyList<LotNeedSnapshot> list && Cache.TryGetValue(list, out NeedIndex found) && found.sourceCount == list.Count
                ? found
                : null;
        }

        /// <summary>The index for a list of lots, or for any sequence (copied first, no cache).</summary>
        public static NeedIndex Of(IEnumerable<LotNeedSnapshot> source)
        {
            if (source is IReadOnlyList<LotNeedSnapshot> list)
            {
                return For(list);
            }
            return new NeedIndex(new List<LotNeedSnapshot>(source));
        }

        /// <summary>Lots with a need for the service.</summary>
        public int Count(CoverageService service) => counts[(int)service];

        public LotNeedSnapshot Lot(CoverageService service, int i) => lots[(int)service][i];

        public ServiceNeed Need(CoverageService service, int i) => needs[(int)service][i];
    }
}
