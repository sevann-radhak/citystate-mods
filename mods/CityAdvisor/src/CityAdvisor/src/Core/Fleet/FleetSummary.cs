using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>The vehicles of one building, or of one fleet, by state.</summary>
    public readonly struct FleetCount
    {
        public FleetCount(int total, int onRoad)
        {
            Total = total;
            OnRoad = onRoad;
        }

        public int Total { get; }

        /// <summary>Moving, at a stop or waiting at a light.</summary>
        public int OnRoad { get; }

        public int Parked => Total - OnRoad;
    }

    /// <summary>
    /// Counts the vehicles of each building and of each fleet. Slots without a vehicle (agent index below 0) are
    /// ignored. This count replaces the game's busesInUse as the source of the bus numbers on the map; the panel
    /// still shows the game's number, and both when they differ. Pure logic.
    /// </summary>
    public sealed class FleetSummary
    {
        public static readonly FleetSummary Empty = new(new Dictionary<int, FleetCount>(), new Dictionary<FleetKind, FleetCount>());

        private readonly IReadOnlyDictionary<int, FleetCount> byLot;
        private readonly IReadOnlyDictionary<FleetKind, FleetCount> byKind;

        private FleetSummary(IReadOnlyDictionary<int, FleetCount> byLot, IReadOnlyDictionary<FleetKind, FleetCount> byKind)
        {
            this.byLot = byLot;
            this.byKind = byKind;
        }

        public static FleetSummary Of(IEnumerable<VehicleSnapshot> vehicles)
        {
            Dictionary<int, (int Total, int OnRoad)> lots = new();
            Dictionary<FleetKind, (int Total, int OnRoad)> kinds = new();
            HashSet<int> seen = new();
            foreach (VehicleSnapshot v in vehicles ?? Enumerable.Empty<VehicleSnapshot>())
            {
                if (!v.Exists || !seen.Add(v.AgentIndex))
                {
                    continue;
                }

                int onRoad = v.OnRoad ? 1 : 0;
                lots.TryGetValue(v.OwnerLot, out (int Total, int OnRoad) lot);
                lots[v.OwnerLot] = (lot.Total + 1, lot.OnRoad + onRoad);
                kinds.TryGetValue(v.Kind, out (int Total, int OnRoad) kind);
                kinds[v.Kind] = (kind.Total + 1, kind.OnRoad + onRoad);
            }

            return new FleetSummary(
                lots.ToDictionary(p => p.Key, p => new FleetCount(p.Value.Total, p.Value.OnRoad)),
                kinds.ToDictionary(p => p.Key, p => new FleetCount(p.Value.Total, p.Value.OnRoad)));
        }

        /// <summary>The vehicles of a building. Null when it has none.</summary>
        public FleetCount? OfLot(int lotIndex)
        {
            return byLot.TryGetValue(lotIndex, out FleetCount c) ? c : (FleetCount?)null;
        }

        /// <summary>The vehicles of one fleet in the buildings read.</summary>
        public FleetCount OfKind(FleetKind kind)
        {
            return byKind.TryGetValue(kind, out FleetCount c) ? c : new FleetCount(0, 0);
        }

        /// <summary>True when the game's "in use" number of a depot differs from the buses on the road.</summary>
        public static bool Differs(int gameInUse, FleetCount count)
        {
            return Math.Max(0, gameInUse) != count.OnRoad;
        }
    }
}
