using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>A building in the way of a wider street: its id, whether it is a public service, and its service category.</summary>
    public readonly struct WideningBuilding
    {
        public WideningBuilding(int id, bool isService, int category)
        {
            Id = id;
            IsService = isService;
            Category = category;
        }

        public int Id { get; }

        public bool IsService { get; }

        public int Category { get; }
    }

    /// <summary>One street of a bus-lane corridor: whether its check worked, whether its width does not change, and what it touches.</summary>
    public sealed class WideningRoad
    {
        public WideningRoad(bool known, bool sameWidth, IReadOnlyList<WideningBuilding> touched)
        {
            Known = known;
            SameWidth = sameWidth;
            Touched = touched ?? System.Array.Empty<WideningBuilding>();
        }

        /// <summary>False when the check could not run for this street (a full buffer, no mesh). Never read as free.</summary>
        public bool Known { get; }

        /// <summary>True when the wider street has the same width: no building is in the way.</summary>
        public bool SameWidth { get; }

        public IReadOnlyList<WideningBuilding> Touched { get; }
    }

    /// <summary>The corridor's totals. A building that touches two streets counts once.</summary>
    public sealed class WideningResult
    {
        public WideningResult(IReadOnlyList<WideningBuilding> services, int others, int unknown, bool allSameWidth)
        {
            Services = services;
            Others = others;
            Unknown = unknown;
            AllSameWidth = allSameWidth;
        }

        /// <summary>Public services in the way, once each, by building id.</summary>
        public IReadOnlyList<WideningBuilding> Services { get; }

        /// <summary>Homes and businesses in the way, once each.</summary>
        public int Others { get; }

        /// <summary>Streets whose check could not run.</summary>
        public int Unknown { get; }

        /// <summary>True when every street keeps its width.</summary>
        public bool AllSameWidth { get; }
    }

    /// <summary>
    /// 1.7.0 B2: unites the buildings in the way of the wider streets of a bus-lane corridor. Pure logic: the game reads the streets
    /// in WideningReader and passes them here.
    /// </summary>
    public static class WideningReport
    {
        /// <summary>The corridor's totals, from the streets' results.</summary>
        public static WideningResult Build(IEnumerable<WideningRoad> roads)
        {
            List<WideningRoad> list = (roads ?? System.Array.Empty<WideningRoad>()).ToList();
            var services = new Dictionary<int, WideningBuilding>();
            var others = new HashSet<int>();
            foreach (WideningRoad road in list)
            {
                if (!road.Known || road.SameWidth)
                {
                    continue;
                }
                foreach (WideningBuilding b in road.Touched)
                {
                    if (b.IsService)
                    {
                        services.TryAdd(b.Id, b);
                    }
                    else
                    {
                        others.Add(b.Id);
                    }
                }
            }

            int unknown = list.Count(r => !r.Known);
            bool allSame = list.Count > 0 && list.All(r => r.Known && r.SameWidth);
            List<WideningBuilding> ordered = services.Values.OrderBy(b => b.Id).ToList();
            return new WideningResult(ordered, others.Count, unknown, allSame);
        }
    }
}
