using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>One node of a line's route (the game's path, node = road × 20 + slot). Stop: the node is a stop visit of this line.</summary>
    public readonly struct RouteNode
    {
        public RouteNode(int node, bool stop)
        {
            Node = node;
            Stop = stop;
        }

        public int Node { get; }

        public bool Stop { get; }
    }

    /// <summary>
    /// The thresholds and limits of the detour search. A detour must save at least <see cref="MinSeconds"/> and
    /// <see cref="MinShare"/> of the part of the line it replaces. <see cref="MaxVisits"/> caps the nodes settled by one search.
    /// </summary>
    public sealed record DetourOptions(double MinSeconds = 60.0, double MinShare = 0.25, int MaxVisits = 200000, int MaxCandidates = 6, int MaxPredicted = 3)
    {
        public static DetourOptions Default { get; } = new();
    }

    /// <summary>A part of a route between two stop visits: its nodes in order (first and last are the ends of the part).</summary>
    /// <remarks>2.3.0 §6.2: FromRoad and ToRoad are the streets of the two stop nodes at the ends of the part.</remarks>
    public sealed record DetourSegment(int FromStop, int ToStop, IReadOnlyList<int> Nodes, int FromRoad = -1, int ToRoad = -1);

    /// <summary>
    /// A detour of one part of a line: the part's seconds now, the seconds of the fastest way (the streets with real traffic), and
    /// the seconds of the way the game's bus line would drive once a stop is added on <see cref="NewRoad"/>.
    /// Stops are 1-based ordinals of the visits along the line.
    /// </summary>
    public sealed record DetourSuggestion(int FromStop, int ToStop, double CurrentSeconds, double FastSeconds, double PredictedSeconds,
        int NewRoad, double NewRoadMeters, IReadOnlyList<int> OldRoads, IReadOnlyList<int> NewRoads, int FromRoad = -1, int ToRoad = -1)
    {
        /// <summary>Seconds saved per trip on the part (predicted).</summary>
        public double SavedSeconds => CurrentSeconds - PredictedSeconds;

        /// <summary>The share of the part's time that is saved (0 to 1).</summary>
        public double SavedShare => CurrentSeconds > 0.0 ? SavedSeconds / CurrentSeconds : 0.0;
    }

    /// <summary>
    /// 1.5.0 P5: detours between stops. Pure. A bus line is driven by the game's bus-line pathfinder between its stops: length over
    /// speed limit, car lanes times 1.25, no congestion. The player cannot choose streets, only stops, so the finder looks for a
    /// fast way between two stops (real traffic time), and for the street where one more stop would make the game's bus line take it.
    /// Times: the bus drives every edge at congestion (LineTimeLosses.EdgeTime) plus junction and lane-change costs.
    /// </summary>
    public static class DetourFinder
    {
        /// <summary>How the search prices an edge.</summary>
        public enum SearchMode
        {
            /// <summary>The time a bus takes now: congestion of the node, speed limit less 4 on bus lanes.</summary>
            Real,

            /// <summary>The game's bus-line pathfinder: length over the speed limit, car lanes times 1.25, no congestion.</summary>
            BusLine,
        }

        /// <summary>The line's parts between stop visits (the nodes strictly between two stop visits).</summary>
        public static IReadOnlyList<DetourSegment> Segments(IReadOnlyList<RouteNode> route)
        {
            List<DetourSegment> result = new();
            if (route == null)
            {
                return result;
            }

            List<int> stops = new();
            for (int i = 0; i < route.Count; i++)
            {
                if (route[i].Stop)
                {
                    stops.Add(i);
                }
            }

            for (int s = 0; s + 1 < stops.Count; s++)
            {
                List<int> nodes = new();
                for (int i = stops[s] + 1; i < stops[s + 1]; i++)
                {
                    nodes.Add(route[i].Node);
                }
                if (nodes.Count > 0)
                {
                    result.Add(new DetourSegment(s + 1, s + 2, nodes, LaneGraph.RoadOf(route[stops[s]].Node), LaneGraph.RoadOf(route[stops[s + 1]].Node)));
                }
            }
            return result;
        }

        /// <summary>
        /// The best detour of the line over its parts: the one that saves the most seconds, or null. Never throws for empty input.
        /// </summary>
        public static DetourSuggestion Find(LaneGraph graph, IReadOnlyList<RouteNode> route, DetourOptions options = null)
        {
            options ??= DetourOptions.Default;
            if (graph == null || route == null)
            {
                return null;
            }
            int parts = 0, notDrivable = 0, noTime = 0, noFast = 0, small = 0;
            double bestGain = 0.0;

            // Step 1 and 2: each part, its time now and the fastest way (real traffic).
            List<(DetourSegment Part, double Current, SearchResult Fast)> pending = new();
            foreach (DetourSegment part in Segments(route))
            {
                parts++;
                if (part.Nodes.Any(n => !graph.IsDrivable(n)))
                {
                    notDrivable++;
                    continue;
                }
                double? current = PathSeconds(graph, part.Nodes, SearchMode.Real);
                if (current == null || current.Value <= 0.0)
                {
                    noTime++;
                    continue;
                }
                SearchResult fast = Search(graph, new[] { part.Nodes[0] }, new HashSet<int> { part.Nodes[^1] }, SearchMode.Real,
                    graph.Zone(LaneGraph.RoadOf(part.Nodes[0])), graph.Zone(LaneGraph.RoadOf(part.Nodes[^1])), options.MaxVisits);
                if (fast == null)
                {
                    noFast++;
                    continue;
                }
                bestGain = Math.Max(bestGain, current.Value - fast.Seconds);
                if (!Meets(current.Value - fast.Seconds, current.Value, options))
                {
                    small++;
                    continue;
                }
                pending.Add((part, current.Value, fast));
            }

            // Step 4: the street where one more stop makes the bus line take the fast way. Best parts first.
            DetourSuggestion best = null;
            foreach (var p in pending.OrderByDescending(c => c.Current - c.Fast.Seconds).Take(options.MaxPredicted))
            {
                DetourSuggestion s = Predict(graph, p.Part, p.Current, p.Fast, options);
                if (s != null && (best == null || s.SavedSeconds > best.SavedSeconds))
                {
                    best = s;
                }
            }
            LastReport = "parts " + parts + ", not drivable " + notDrivable + ", no time " + noTime + ", no fast way " + noFast + ", small gain " + small
                + " (best " + bestGain.ToString("F0") + " s), checked " + pending.Count + ", found " + (best != null);
            return best;
        }

        /// <summary>Developer log: what the last <see cref="Find"/> saw (parts skipped and why). Written by the worker, read by the log.</summary>
        public static volatile string LastReport;

        /// <summary>True when a saving passes both thresholds.</summary>
        public static bool Meets(double saved, double current, DetourOptions options) =>
            saved >= options.MinSeconds && current > 0.0 && saved >= options.MinShare * current;

        /// <summary>
        /// The street of the fast way (not on the part now) that, with a stop, the game's bus line takes; the predicted saving must
        /// still pass the thresholds. Streets nearer the middle of the fast way win ties of one second.
        /// </summary>
        private static DetourSuggestion Predict(LaneGraph graph, DetourSegment part, double current, SearchResult fast, DetourOptions options)
        {
            List<int> oldRoads = part.Nodes.Select(LaneGraph.RoadOf).Distinct().ToList();
            List<int> fastRoads = fast.Path.Select(LaneGraph.RoadOf).ToList();
            int middle = fastRoads.Count / 2;
            List<int> candidates = fastRoads
                .Distinct()
                .Where(r => !oldRoads.Contains(r) && graph.Zone(r) < 0 && graph.Limit(r) > 0.0)
                .OrderBy(r => Math.Abs(fastRoads.IndexOf(r) - middle))
                .Take(options.MaxCandidates)
                .ToList();

            DetourSuggestion best = null;
            foreach (int road in candidates)
            {
                List<int> way = StopWay(graph, part, road, options.MaxVisits);
                if (way == null)
                {
                    continue;
                }
                double? predicted = PathSeconds(graph, way, SearchMode.Real);
                if (predicted == null || !Meets(current - predicted.Value, current, options))
                {
                    continue;
                }
                if (best == null || current - predicted.Value > best.SavedSeconds + 1.0)
                {
                    List<int> newRoads = way.Select(LaneGraph.RoadOf).Distinct().ToList();
                    double meters = 0.0;
                    for (int i = 0; i + 1 < way.Count; i++)
                    {
                        if (LaneGraph.RoadOf(way[i + 1]) == road && graph.TryEdge(way[i], way[i + 1], out double length))
                        {
                            meters += length;
                        }
                    }
                    best = new DetourSuggestion(part.FromStop, part.ToStop, current, fast.Seconds, predicted.Value, road, meters, oldRoads, newRoads, part.FromRoad, part.ToRoad);
                }
            }
            return best;
        }

        /// <summary>
        /// The game's bus-line way between the ends of a part with a stop on <paramref name="road"/>: the first leg to any lane of the
        /// road, the second from there to the end. Null when a leg does not exist.
        /// </summary>
        public static List<int> StopWay(LaneGraph graph, DetourSegment part, int road, int maxVisits)
        {
            HashSet<int> lanes = new();
            for (int slot = 0; slot < LaneGraph.SlotsPerRoad; slot++)
            {
                int node = LaneGraph.NodeOf(road, slot);
                if (graph.IsDrivable(node))
                {
                    _ = lanes.Add(node);
                }
            }
            if (lanes.Count == 0)
            {
                return null;
            }

            int first = part.Nodes[0];
            int last = part.Nodes[^1];
            SearchResult leg1 = Search(graph, new[] { first }, lanes, SearchMode.BusLine, graph.Zone(LaneGraph.RoadOf(first)), -1, maxVisits);
            if (leg1 == null)
            {
                return null;
            }
            int stop = leg1.Path[^1];
            SearchResult leg2 = Search(graph, new[] { stop }, new HashSet<int> { last }, SearchMode.BusLine, -1, graph.Zone(LaneGraph.RoadOf(last)), maxVisits);
            if (leg2 == null)
            {
                return null;
            }
            List<int> way = new(leg1.Path);
            way.AddRange(leg2.Path.Skip(1));
            return way;
        }

        /// <summary>The seconds of a node path (consecutive nodes must be joined by an edge), or null when a step does not exist.</summary>
        public static double? PathSeconds(LaneGraph graph, IReadOnlyList<int> nodes, SearchMode mode)
        {
            double total = 0.0;
            for (int i = 0; i + 1 < nodes.Count; i++)
            {
                if (!graph.TryEdge(nodes[i], nodes[i + 1], out double length))
                {
                    return null;
                }
                double? step = StepSeconds(graph, nodes[i], nodes[i + 1], length, mode);
                if (step == null)
                {
                    return null;
                }
                total += step.Value;
            }
            return total;
        }

        /// <summary>
        /// The seconds of one step from a to b (b drivable): the edge's time, the junction when the road changes, the lane change
        /// when it stays on the road and the lane slot changes (the game's Walk costs). Null when the edge cannot be driven.
        /// </summary>
        private static double? StepSeconds(LaneGraph graph, int a, int b, double length, SearchMode mode)
        {
            int roadB = LaneGraph.RoadOf(b);
            double seconds;
            if (mode == SearchMode.Real)
            {
                seconds = LineTimeLosses.EdgeTime(new RouteEdge(roadB, length, graph.Limit(roadB), graph.Congestion(b), graph.Commute(a)), graph.Congestion(b));
            }
            else
            {
                double limit = graph.Limit(roadB);
                if (limit <= 0.0)
                {
                    return null;
                }
                seconds = length / limit;
                if (graph.Commute(b) == LaneGraph.CarCommute)
                {
                    seconds *= 1.25;
                }
            }

            if (LaneGraph.RoadOf(a) != roadB)
            {
                seconds += graph.Crossing(a) switch
                {
                    1 => graph.JunctionSeconds,
                    2 => graph.JunctionLightSeconds,
                    _ => 0.0,
                };
            }
            else if (LaneGraph.SlotOf(a) % 10 != LaneGraph.SlotOf(b) % 10)
            {
                seconds += graph.LaneChangeSeconds;
            }
            return seconds;
        }

        /// <summary>The result of a search: the node path (start to goal) and its seconds.</summary>
        public sealed record SearchResult(IReadOnlyList<int> Path, double Seconds);

        /// <summary>
        /// Dijkstra over the lane graph from the starts to any goal. Only drivable nodes; a private zone of a lot is never entered
        /// unless it is the start or the goal zone. Null when no goal is reached, or when more than <paramref name="maxVisits"/> nodes
        /// were settled (the cap).
        /// </summary>
        public static SearchResult Search(LaneGraph graph, IEnumerable<int> starts, ISet<int> goals, SearchMode mode, int startZone, int goalZone, int maxVisits)
        {
            Dictionary<int, double> dist = new();
            Dictionary<int, int> parent = new();
            HashSet<int> settled = new();
            MinHeap heap = new();
            foreach (int s in starts)
            {
                if (!graph.IsDrivable(s))
                {
                    continue;
                }
                dist[s] = 0.0;
                parent[s] = -1;
                heap.Push(0.0, s);
            }

            while (heap.Count > 0)
            {
                (double d, int n) = heap.Pop();
                if (!settled.Add(n))
                {
                    continue;
                }
                if (settled.Count > maxVisits)
                {
                    return null;
                }
                if (goals.Contains(n))
                {
                    List<int> path = new();
                    for (int at = n; at != -1; at = parent[at])
                    {
                        path.Add(at);
                    }
                    path.Reverse();
                    return new SearchResult(path, d);
                }

                for (int j = graph.EdgeBegin(n); j < graph.EdgeEnd(n); j++)
                {
                    int b = graph.EdgeTargetAt(j);
                    if (!graph.IsDrivable(b) || settled.Contains(b))
                    {
                        continue;
                    }
                    int zone = graph.Zone(LaneGraph.RoadOf(b));
                    if (zone >= 0 && zone != startZone && zone != goalZone)
                    {
                        continue;
                    }
                    double? step = StepSeconds(graph, n, b, graph.EdgeLengthAt(j), mode);
                    if (step == null)
                    {
                        continue;
                    }
                    double next = d + step.Value;
                    if (!dist.TryGetValue(b, out double old) || next < old)
                    {
                        dist[b] = next;
                        parent[b] = n;
                        heap.Push(next, b);
                    }
                }
            }
            return null;
        }

        /// <summary>A binary min-heap of (seconds, node). netstandard2.1 has no PriorityQueue.</summary>
        private sealed class MinHeap
        {
            private readonly List<(double Cost, int Node)> items = new();

            public int Count => items.Count;

            public void Push(double cost, int node)
            {
                items.Add((cost, node));
                int i = items.Count - 1;
                while (i > 0)
                {
                    int parentIndex = (i - 1) / 2;
                    if (items[parentIndex].Cost <= items[i].Cost)
                    {
                        break;
                    }
                    (items[parentIndex], items[i]) = (items[i], items[parentIndex]);
                    i = parentIndex;
                }
            }

            public (double Cost, int Node) Pop()
            {
                (double Cost, int Node) top = items[0];
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int left = (2 * i) + 1;
                    int right = left + 1;
                    int smallest = i;
                    if (left < items.Count && items[left].Cost < items[smallest].Cost)
                    {
                        smallest = left;
                    }
                    if (right < items.Count && items[right].Cost < items[smallest].Cost)
                    {
                        smallest = right;
                    }
                    if (smallest == i)
                    {
                        break;
                    }
                    (items[smallest], items[i]) = (items[i], items[smallest]);
                    i = smallest;
                }
                return top;
            }
        }
    }
}
