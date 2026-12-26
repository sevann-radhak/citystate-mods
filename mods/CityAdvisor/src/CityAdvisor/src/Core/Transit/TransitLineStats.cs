using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>The game's numbers of one line (TransitLineData). Copied; only the cost per rider is computed.</summary>
    public sealed record TransitLineStats
    {
        /// <summary>The line (TrafficManager.allPaths index) the numbers belong to. -1 when the game gives none.</summary>
        public int LineId { get; init; } = -1;

        public int Users { get; init; }

        public int Assigned { get; init; }

        public int Optimal { get; init; }

        public int Stops { get; init; }

        public float LengthMeters { get; init; }

        public float Speed { get; init; }

        /// <summary>What the buses and the stops of the line cost in a month (TransitLineData.totalCost).</summary>
        public float TotalCost { get; init; }

        /// <summary>
        /// The monthly cost for each rider, before the tickets. 0 with no riders: there is no such number. The game had this field
        /// (costPerCommuter) until its build of 2026-12-24; the total cost is in both builds, so the mod divides.
        /// </summary>
        public float CostPerCommuter => Users > 0 ? TotalCost / Users : 0f;

        /// <summary>The line has free tickets (TransitLineData.freeTickets).</summary>
        public bool FreeTickets { get; init; }

        /// <summary>What the tickets bring in a month (TransitLineData.Tickets). 0 when they are free.</summary>
        public float Tickets { get; init; }

        /// <summary>One monthly ticket: Budget.WageIndex(). Each rider pays one a month.</summary>
        public float TicketPrice { get; init; } = 1f;

        public float Balance => Tickets - TotalCost;

        /// <summary>What the riders of now would pay with tickets on.</summary>
        public float TicketsIfPaid => Users * TicketPrice;

        /// <summary>More riders needed to cover the cost, as the game's tooltip counts them. 0 when covered.</summary>
        public int RidersMissing => TicketPrice > 0f ? Math.Max(0, (int)Math.Ceiling(TotalCost / TicketPrice) - Users) : 0;

        /// <summary>Buses the line still needs to reach the game's optimal number. Zero when it has enough.</summary>
        public int MissingBuses => Math.Max(0, Optimal - Assigned);

        /// <summary>
        /// Pairs the lines with their numbers. The game keeps two lists (transitBusLines, transitBusLineData) that
        /// should have the same count. When the counts differ, no line gets numbers: the lines are still drawn.
        /// A line id in the numbers wins over the list order.
        /// </summary>
        public static IReadOnlyDictionary<int, TransitLineStats> Match(IReadOnlyList<int> lineIds, IReadOnlyList<TransitLineStats> stats)
        {
            Dictionary<int, TransitLineStats> result = new();
            if (lineIds == null || stats == null || lineIds.Count != stats.Count)
            {
                return result;
            }

            HashSet<int> ids = new(lineIds);
            for (int i = 0; i < lineIds.Count; i++)
            {
                TransitLineStats s = stats[i];
                if (s == null)
                {
                    continue;
                }

                int id = s.LineId >= 0 && ids.Contains(s.LineId) ? s.LineId : lineIds[i];
                result[id] = s;
            }
            return result;
        }
    }
}
