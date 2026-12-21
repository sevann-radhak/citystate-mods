using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>What the player does with a proposal of suggested stops.</summary>
    public enum PlanKind
    {
        /// <summary>A line passes close: the stop goes on its route (the pin is on the route).</summary>
        AddStop,

        /// <summary>A line is near: reroute it to the stop.</summary>
        Extend,

        /// <summary>No line is near: make a new line from the stop to a job area.</summary>
        NewLine,
    }

    /// <summary>A place where many jobs are within walking reach. Drawn as the pin "J".</summary>
    public sealed record JobArea(float X, float Y, float Z, int Jobs);

    /// <summary>A job area with the label of its pin on the map ("J", or "J1", "J2" when there are several).</summary>
    public sealed record JobPin(string Label, JobArea Area);

    /// <summary>
    /// One thing to do for the homes with no stop. A proposal holds one stop or a few close ones (all within <see cref="LinePlanHint.GroupMeters"/>
    /// of the first), the nearest bus line and what to do with it, and the job area where riders go.
    /// </summary>
    /// <param name="Number">1, 2, ...: the number of the pins of its stops.</param>
    /// <param name="Stops">The stops of the proposal, the one that reaches most residents first.</param>
    /// <param name="Residents">Residents the stops reach (not counted by an earlier proposal).</param>
    /// <param name="LineNumber">The number of the nearest line (the one the player sees); 0 when no line is near enough to be named.</param>
    /// <param name="LineMeters">Distance from the first pin to the line's route (the length of the new route of an extension). Infinity without a line.</param>
    /// <param name="LinePoint">For an extension, the point of the route nearest to the first stop (the guide line ends there). Null otherwise:
    /// the pins of an added stop are already on the route.</param>
    /// <param name="Job">The job area to reach. Null when the city has none worth a pin.</param>
    /// <param name="JobMeters">Distance from the first stop to the job area.</param>
    /// <param name="LineJobs">Jobs within walking reach of the stops of the nearest line (0 for a new line).</param>
    /// <param name="LineId">The id of the nearest line (0 for a new line): the map draws its route with the proposal.</param>
    public sealed record StopProposal(int Number, PlanKind Kind, IReadOnlyList<SuggestedStop> Stops, int Residents, int LineNumber, float LineMeters,
        MapPoint? LinePoint, JobArea Job, string JobLabel, float JobMeters, int LineJobs, int LineId = 0)
    {
        /// <summary>True when the nearest line already has stops with jobs within reach: riders can get off at work.</summary>
        public bool LineReachesJobs => LineJobs >= LinePlanHint.MinLineJobs;

        public SuggestedStop First => Stops[0];
    }

    /// <summary>What the coverage card and the map show for the suggested stops.</summary>
    /// <param name="Walkable">True when a new line was left out because its homes walk to their jobs.</param>
    public sealed record StopPlan(IReadOnlyList<StopProposal> Proposals, IReadOnlyList<JobPin> JobPins, bool Walkable = false)
    {
        public static readonly StopPlan Empty = new(Array.Empty<StopProposal>(), Array.Empty<JobPin>());
    }

    /// <summary>
    /// Says what to do with each suggested stop (1.2.1, round 3): add it to the bus line that passes near, extend a line that is near, or
    /// make a new line from it to the nearest job area. Close stops are one proposal; two stops far apart are two. Pure and deterministic:
    /// no Unity, safe on a worker thread.
    /// </summary>
    public static class LinePlanHint
    {
        /// <summary>A line whose route passes this close (m) gets the stop on it.</summary>
        public const float AddStopMeters = 300f;

        /// <summary>A line up to this far (m) is extended to the stop; farther away, the stop needs a new line.</summary>
        public const float ExtendMeters = 1000f;

        /// <summary>Stops within this distance (m) of the first stop of a proposal belong to it.</summary>
        public const float GroupMeters = 1200f;

        /// <summary>A job area has at least this many jobs within reach, and a quarter of the best area's.</summary>
        public const int MinJobAreaJobs = 150;

        /// <summary>A line "already reaches jobs" when the jobs near its stops are at least this many.</summary>
        public const int MinLineJobs = 100;

        /// <summary>
        /// A new line needs a trip of at least this many walking reaches. On a shorter trip people walk, and the line is wasted money.
        /// 1.4.1 B1: 2 reaches (800 m) was too long. The game walks with the chance (3 - distance / drive time) / 2, and the drive
        /// time has 2 to 8 minutes of parking in it: at 800 m about half the people take the car. Under one reach (400 m) most walk.
        /// A compact city of 14,000 people got no line at all.
        /// </summary>
        public const float MinTripReaches = 1f;

        private const float JobAreaShareOfBest = 0.25f;
        private const int MaxJobAreas = 8;

        /// <summary>A stop moved onto its line keeps this share of the residents of the cluster, or the proposal becomes an extension.</summary>
        public const float KeepShare = 0.60f;

        private sealed class Draft
        {
            public List<SuggestedStop> Stops;
            public PlanKind Kind;
            public TransitLine Line;
            public float LineMeters;
            public MapPoint? LinePoint;
            public JobArea Job;
            public float JobMeters;
            public int LineJobs;
        }

        /// <param name="stops">The suggested stops of <see cref="StopSuggester"/>, the best first.</param>
        /// <param name="lines">The bus lines of the city.</param>
        /// <param name="lots">The lots with people and jobs.</param>
        /// <param name="reach">The game's walking reach to a stop (m).</param>
        /// <param name="uncovered">Indexes (in <paramref name="lots"/>) of the lots with no stop in reach. With them, a stop moved onto its line
        /// is counted again from its new place; without them the count of the suggestion is kept.</param>
        public static StopPlan Plan(IReadOnlyList<SuggestedStop> stops, IReadOnlyList<TransitLine> lines, IReadOnlyList<LotPoint> lots, float reach,
            IReadOnlyList<int> uncovered = null)
        {
            if (stops == null || stops.Count == 0)
            {
                return StopPlan.Empty;
            }

            lines ??= Array.Empty<TransitLine>();
            lots ??= Array.Empty<LotPoint>();
            float walk = reach > 0f ? reach : TransitAdvisor.DefaultReachMeters;
            IReadOnlyList<JobArea> areas = JobAreas(lots, walk);
            Dictionary<int, int> lineJobs = new();
            bool recount = uncovered != null && uncovered.Count > 0 && lots.Count > 0;
            bool[] claimed = recount ? new bool[lots.Count] : null;

            List<List<SuggestedStop>> groups = Group(stops);
            List<Draft> drafts = new();
            bool walkable = false;
            for (int g = 0; g < groups.Count; g++)
            {
                List<SuggestedStop> group = groups[g];
                SuggestedStop first = group[0];
                TransitLine line = Nearest(lines, first, out float lineMeters, out MapPoint? linePoint);
                PlanKind kind = line == null || lineMeters > ExtendMeters ? PlanKind.NewLine
                    : lineMeters <= AddStopMeters ? PlanKind.AddStop : PlanKind.Extend;

                List<SuggestedStop> finalStops = group;
                if (kind == PlanKind.AddStop)
                {
                    // The stop goes ON the route (the point a bus passes). The people it reaches from there are counted again.
                    List<SuggestedStop> onLine = new();
                    List<SuggestedStop> left = new();
                    for (int i = 0; i < group.Count; i++)
                    {
                        SuggestedStop s = group[i];
                        MapPoint? at = i == 0 ? linePoint : PointOnLine(line, s, AddStopMeters);
                        if (at.HasValue && Moved(s, at.Value, lots, uncovered, claimed, walk, out SuggestedStop moved))
                        {
                            onLine.Add(moved);
                            Claim(claimed, lots, uncovered, moved.X, moved.Z, walk);
                        }
                        else if (i == 0)
                        {
                            kind = PlanKind.Extend;   // The line keeps too few of these people: extend it to the pin
                            break;
                        }
                        else
                        {
                            left.Add(s);
                        }
                    }

                    if (kind == PlanKind.AddStop)
                    {
                        finalStops = onLine;
                        if (left.Count > 0)
                        {
                            groups.AddRange(Group(left));   // Stops that do not fit on this line get a proposal of their own
                        }
                    }
                }

                if (kind != PlanKind.AddStop)
                {
                    foreach (SuggestedStop s in group)
                    {
                        Claim(claimed, lots, uncovered, s.X, s.Z, walk);
                    }
                }

                SuggestedStop head = finalStops[0];
                JobArea job = NearestJobArea(areas, head, out float jobMeters);
                if (kind == PlanKind.NewLine && job != null && jobMeters < walk * MinTripReaches)
                {
                    // The nearest jobs are a walk away: the line is for the nearest area that is not. Without one, no line is needed.
                    job = NearestJobArea(areas, head, out jobMeters, walk * MinTripReaches);
                    if (job == null)
                    {
                        walkable = true;
                        continue;
                    }
                }

                int jobsOfLine = 0;
                if (kind != PlanKind.NewLine && !lineJobs.TryGetValue(line.Id, out jobsOfLine))
                {
                    jobsOfLine = JobsNear(line, lots, walk);
                    lineJobs[line.Id] = jobsOfLine;
                }

                // A line that already reaches jobs needs no job pin; a new line, or a line with few jobs, does.
                bool needsJob = kind == PlanKind.NewLine || jobsOfLine < MinLineJobs;
                drafts.Add(new Draft
                {
                    Stops = finalStops,
                    Kind = kind,
                    Line = kind == PlanKind.NewLine ? null : line,
                    LineMeters = kind == PlanKind.NewLine ? float.PositiveInfinity : lineMeters,
                    LinePoint = kind == PlanKind.Extend ? linePoint : null,   // The pin of an added stop is on the line: no guide
                    Job = needsJob ? job : null,
                    JobMeters = jobMeters,
                    LineJobs = jobsOfLine,
                });
            }

            // Distinct job areas that are used, in the order of the proposals, to name the pins.
            List<JobArea> used = new();
            foreach (Draft d in drafts)
            {
                if (d.Job != null && !used.Contains(d.Job))
                {
                    used.Add(d.Job);
                }
            }

            List<JobPin> pins = used.Select((a, i) => new JobPin(used.Count == 1 ? "J" : "J" + (i + 1), a)).ToList();
            List<StopProposal> proposals = new();
            for (int i = 0; i < drafts.Count; i++)
            {
                Draft r = drafts[i];
                JobPin pin = r.Job == null ? null : pins.First(p => p.Area == r.Job);
                proposals.Add(new StopProposal(i + 1, r.Kind, r.Stops, r.Stops.Sum(s => s.Residents), r.Line?.Number ?? 0, r.LineMeters, r.LinePoint,
                    r.Job, pin?.Label, r.JobMeters, r.LineJobs, r.Line?.Id ?? 0));
            }
            return new StopPlan(proposals, pins, walkable);
        }

        /// <summary>Groups: a stop joins the first group whose first stop is within <see cref="GroupMeters"/>, else it starts one.</summary>
        private static List<List<SuggestedStop>> Group(IEnumerable<SuggestedStop> stops)
        {
            List<List<SuggestedStop>> groups = new();
            foreach (SuggestedStop stop in stops)
            {
                List<SuggestedStop> home = groups.FirstOrDefault(g => Ground(g[0], stop) <= GroupMeters);
                if (home == null)
                {
                    groups.Add(new List<SuggestedStop> { stop });
                }
                else
                {
                    home.Add(stop);
                }
            }
            return groups;
        }

        /// <summary>The point of the line's route nearest to the stop, when it is at most <paramref name="max"/> metres away.</summary>
        private static MapPoint? PointOnLine(TransitLine line, SuggestedStop stop, float max)
        {
            IReadOnlyList<MapPoint> route = line.Points.Count >= 2 ? line.Points : line.Stops;
            if (route.Count == 0)
            {
                return null;
            }

            if (route.Count == 1)
            {
                return TransitGeometry.ToPolyline(stop.X, stop.Z, route) <= max ? route[0] : null;
            }

            float[] cumulative = TransitGeometry.Cumulative(route);
            float arc = TransitGeometry.Project(stop.X, stop.Z, route, cumulative, out float d);
            return d <= max ? TransitGeometry.PointAt(route, cumulative, arc) : null;
        }

        /// <summary>
        /// The stop moved to a point of its line, with the residents and jobs it reaches from there (lots no stop reaches, not counted by
        /// an earlier proposal). False when it keeps less than <see cref="KeepShare"/> of the residents it had, or fewer than
        /// <see cref="StopSuggester.MinResidents"/>.
        /// </summary>
        private static bool Moved(SuggestedStop stop, MapPoint at, IReadOnlyList<LotPoint> lots, IReadOnlyList<int> uncovered, bool[] claimed, float reach,
            out SuggestedStop moved)
        {
            int residents = stop.Residents;
            int jobs = stop.Jobs;
            if (claimed != null)
            {
                residents = 0;
                jobs = 0;
                foreach (int index in uncovered)
                {
                    if (index >= 0 && index < lots.Count && !claimed[index] && TransitGeometry.Manhattan(at.X, at.Z, lots[index].X, lots[index].Z) <= reach)
                    {
                        residents += lots[index].Residents;
                        jobs += lots[index].Jobs;
                    }
                }
                if (residents < StopSuggester.MinResidents || residents < stop.Residents * KeepShare)
                {
                    moved = null;
                    return false;
                }
            }
            moved = new SuggestedStop(at.X, at.Y, at.Z, residents, jobs, stop.RoadIndex);
            return true;
        }

        private static void Claim(bool[] claimed, IReadOnlyList<LotPoint> lots, IReadOnlyList<int> uncovered, float x, float z, float reach)
        {
            if (claimed == null)
            {
                return;
            }

            foreach (int index in uncovered)
            {
                if (index >= 0 && index < lots.Count && TransitGeometry.Manhattan(x, z, lots[index].X, lots[index].Z) <= reach)
                {
                    claimed[index] = true;
                }
            }
        }

        /// <summary>The areas with most jobs within reach, the biggest first. Cells of one reach; a cell counts its eight neighbours too.</summary>
        public static IReadOnlyList<JobArea> JobAreas(IReadOnlyList<LotPoint> lots, float reach)
        {
            Dictionary<(int, int), (double Jobs, double X, double Z, double Y)> cells = new();
            foreach (LotPoint lot in lots)
            {
                if (lot.Jobs <= 0)
                {
                    continue;
                }
                (int, int) key = ((int)Math.Floor(lot.X / reach), (int)Math.Floor(lot.Z / reach));
                cells.TryGetValue(key, out var c);
                cells[key] = (c.Jobs + lot.Jobs, c.X + (lot.X * lot.Jobs), c.Z + (lot.Z * lot.Jobs), c.Y + (lot.Y * lot.Jobs));
            }
            if (cells.Count == 0)
            {
                return Array.Empty<JobArea>();
            }

            Dictionary<(int, int), (double Jobs, double X, double Z, double Y)> around = new();
            foreach (KeyValuePair<(int, int), (double Jobs, double X, double Z, double Y)> cell in cells)
            {
                double jobs = 0, x = 0, z = 0, y = 0;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (cells.TryGetValue((cell.Key.Item1 + dx, cell.Key.Item2 + dz), out var n))
                        {
                            jobs += n.Jobs;
                            x += n.X;
                            z += n.Z;
                            y += n.Y;
                        }
                    }
                }
                around[cell.Key] = (jobs, x, z, y);
            }

            double best = around.Values.Max(v => v.Jobs);
            double minimum = Math.Max(MinJobAreaJobs, best * JobAreaShareOfBest);
            List<JobArea> areas = new();
            foreach (KeyValuePair<(int, int), (double Jobs, double X, double Z, double Y)> cell in around
                .OrderByDescending(p => p.Value.Jobs).ThenBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2))
            {
                if (cell.Value.Jobs < minimum || areas.Count >= MaxJobAreas)
                {
                    break;
                }

                // Only a local maximum: the neighbour with more jobs (or an earlier tie) is the area.
                bool beaten = false;
                for (int dx = -1; dx <= 1 && !beaten; dx++)
                {
                    for (int dz = -1; dz <= 1 && !beaten; dz++)
                    {
                        if ((dx != 0 || dz != 0) && around.TryGetValue((cell.Key.Item1 + dx, cell.Key.Item2 + dz), out var n)
                            && (n.Jobs > cell.Value.Jobs || (n.Jobs == cell.Value.Jobs && (cell.Key.Item1 + dx, cell.Key.Item2 + dz).CompareTo(cell.Key) < 0)))
                        {
                            beaten = true;
                        }
                    }
                }
                if (!beaten)
                {
                    areas.Add(new JobArea((float)(cell.Value.X / cell.Value.Jobs), (float)(cell.Value.Y / cell.Value.Jobs), (float)(cell.Value.Z / cell.Value.Jobs), (int)Math.Round(cell.Value.Jobs)));
                }
            }
            return areas;
        }

        private static JobArea NearestJobArea(IReadOnlyList<JobArea> areas, SuggestedStop stop, out float meters, float min = 0f)
        {
            JobArea best = null;
            meters = float.PositiveInfinity;
            foreach (JobArea area in areas)
            {
                float d = Ground(stop.X, stop.Z, area.X, area.Z);
                if (d >= min && d < meters)
                {
                    meters = d;
                    best = area;
                }
            }
            return best;
        }

        /// <summary>The line whose route is nearest to the stop, its distance and the nearest point of the route. Null when no line has a route.</summary>
        private static TransitLine Nearest(IReadOnlyList<TransitLine> lines, SuggestedStop stop, out float meters, out MapPoint? point)
        {
            TransitLine best = null;
            meters = float.PositiveInfinity;
            point = null;
            foreach (TransitLine line in lines)
            {
                IReadOnlyList<MapPoint> route = line.Points.Count >= 2 ? line.Points : line.Stops;
                if (route.Count == 0)
                {
                    continue;
                }

                float d;
                MapPoint at;
                if (route.Count == 1)
                {
                    d = TransitGeometry.ToPolyline(stop.X, stop.Z, route);
                    at = route[0];
                }
                else
                {
                    float[] cumulative = TransitGeometry.Cumulative(route);
                    float arc = TransitGeometry.Project(stop.X, stop.Z, route, cumulative, out d);
                    at = TransitGeometry.PointAt(route, cumulative, arc);
                }
                if (d < meters)
                {
                    meters = d;
                    best = line;
                    point = at;
                }
            }
            return best;
        }

        /// <summary>Jobs of the lots within walking reach of any stop of the line.</summary>
        private static int JobsNear(TransitLine line, IReadOnlyList<LotPoint> lots, float reach)
        {
            if (line.Stops.Count == 0)
            {
                return 0;
            }

            PointGrid grid = new(line.Stops, reach);
            int jobs = 0;
            foreach (LotPoint lot in lots)
            {
                if (lot.Jobs > 0 && grid.AnyWithin(lot.X, lot.Z, reach))
                {
                    jobs += lot.Jobs;
                }
            }
            return jobs;
        }

        private static float Ground(SuggestedStop a, SuggestedStop b)
        {
            return Ground(a.X, a.Z, b.X, b.Z);
        }

        private static float Ground(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt((dx * dx) + (dz * dz));
        }
    }
}
