using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>A place on a road where a new bus stop would reach people who have no stop now. A point, not a route.</summary>
    public sealed record SuggestedStop(float X, float Y, float Z, int Residents, int Jobs, int RoadIndex);

    /// <summary>
    /// Suggested bus stops (1.2.1, option A). A greedy maximum coverage over the lots that have no stop in reach: each step takes
    /// the road point that covers the most residents not covered yet (Manhattan reach, like the game), then those lots count as
    /// covered. Candidates are points of the roads (the middle and the two quarter points), never a highway or a pedestrian road, so
    /// every suggestion is a place where the game can put a stop. Pure and deterministic: no Unity, safe on a worker thread.
    /// </summary>
    public static class StopSuggester
    {
        /// <summary>Most stops suggested for the card.</summary>
        public const int MaxStops = 5;

        /// <summary>A suggestion must reach at least this many residents that are not reached by an earlier one.</summary>
        public const int MinResidents = 200;

        /// <summary>...and at least this share of what the best suggestion reaches: a stop for 20 people next to one for 13,000 is noise.</summary>
        public const float MinShareOfBest = 0.10f;

        /// <summary>True when a stop can be put on the road: no highway, no pedestrian street.</summary>
        public static bool CanHaveStop(RoadSnapshot road)
        {
            return road != null && !road.IsHighway && !road.IsPedestrian;
        }

        /// <param name="lots">The lots of the advice input.</param>
        /// <param name="uncovered">Indexes (in <paramref name="lots"/>) of the lots with people and no stop in reach.</param>
        /// <param name="roads">The roads of the city.</param>
        /// <param name="reach">The game's walking reach to a stop (Manhattan, metres).</param>
        /// <param name="max">Most suggestions.</param>
        public static IReadOnlyList<SuggestedStop> Suggest(IReadOnlyList<LotPoint> lots, IReadOnlyList<int> uncovered, IReadOnlyList<RoadSnapshot> roads,
            float reach, int max = MaxStops)
        {
            if (lots == null || uncovered == null || roads == null || uncovered.Count == 0 || roads.Count == 0 || reach <= 0f || max <= 0)
            {
                return Array.Empty<SuggestedStop>();
            }

            // Uncovered lots in a grid of one reach per cell.
            Dictionary<(int, int), List<int>> grid = new();
            bool[] covered = new bool[lots.Count];
            foreach (int index in uncovered)
            {
                if (index < 0 || index >= lots.Count)
                {
                    continue;
                }
                (int, int) key = CellOf(lots[index].X, lots[index].Z, reach);
                if (!grid.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    grid[key] = list;
                }
                list.Add(index);
            }
            if (grid.Count == 0)
            {
                return Array.Empty<SuggestedStop>();
            }

            // Candidates: points of the roads that have at least one uncovered lot near.
            List<(MapPoint Point, int Road)> candidates = new();
            foreach (RoadSnapshot road in roads)
            {
                if (!CanHaveStop(road))
                {
                    continue;
                }
                MapPoint a = Lerp(road.Start, road.Mid, 0.5f);
                MapPoint b = Lerp(road.Mid, road.End, 0.5f);
                foreach (MapPoint p in new[] { road.Mid, a, b })
                {
                    if (HasLotsNear(grid, p, reach))
                    {
                        candidates.Add((p, road.Index));
                    }
                }
            }

            List<SuggestedStop> result = new();
            for (int step = 0; step < max && candidates.Count > 0; step++)
            {
                int bestResidents = 0, bestJobs = 0, best = -1;
                for (int c = 0; c < candidates.Count; c++)
                {
                    Sum(lots, grid, covered, candidates[c].Point, reach, out int residents, out int jobs);
                    if (residents > bestResidents || (residents == bestResidents && residents > 0 && jobs > bestJobs))
                    {
                        bestResidents = residents;
                        bestJobs = jobs;
                        best = c;
                    }
                }
                int floor = result.Count == 0 ? MinResidents : Math.Max(MinResidents, (int)Math.Ceiling(result[0].Residents * MinShareOfBest));
                if (best < 0 || bestResidents < floor)
                {
                    break;
                }

                (MapPoint point, int roadIndex) = candidates[best];
                result.Add(new SuggestedStop(point.X, point.Y, point.Z, bestResidents, bestJobs, roadIndex));
                MarkCovered(lots, grid, covered, point, reach);
                candidates.RemoveAt(best);
            }
            return result;
        }

        private static (int, int) CellOf(float x, float z, float cell)
        {
            return ((int)Math.Floor(x / cell), (int)Math.Floor(z / cell));
        }

        private static MapPoint Lerp(MapPoint a, MapPoint b, float t)
        {
            return new MapPoint(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
        }

        private static bool HasLotsNear(Dictionary<(int, int), List<int>> grid, MapPoint p, float reach)
        {
            (int cx, int cz) = CellOf(p.X, p.Z, reach);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (grid.ContainsKey((cx + dx, cz + dz)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void Sum(IReadOnlyList<LotPoint> lots, Dictionary<(int, int), List<int>> grid, bool[] covered, MapPoint p, float reach,
            out int residents, out int jobs)
        {
            residents = 0;
            jobs = 0;
            (int cx, int cz) = CellOf(p.X, p.Z, reach);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!grid.TryGetValue((cx + dx, cz + dz), out List<int> list))
                    {
                        continue;
                    }
                    foreach (int i in list)
                    {
                        if (!covered[i] && TransitGeometry.Manhattan(p.X, p.Z, lots[i].X, lots[i].Z) <= reach)
                        {
                            residents += lots[i].Residents;
                            jobs += lots[i].Jobs;
                        }
                    }
                }
            }
        }

        private static void MarkCovered(IReadOnlyList<LotPoint> lots, Dictionary<(int, int), List<int>> grid, bool[] covered, MapPoint p, float reach)
        {
            (int cx, int cz) = CellOf(p.X, p.Z, reach);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!grid.TryGetValue((cx + dx, cz + dz), out List<int> list))
                    {
                        continue;
                    }
                    foreach (int i in list)
                    {
                        if (TransitGeometry.Manhattan(p.X, p.Z, lots[i].X, lots[i].Z) <= reach)
                        {
                            covered[i] = true;
                        }
                    }
                }
            }
        }
    }
}
