// 2.6.0 B2, corrected in B8 (PC2 measures): free check per cell with a grid index; no street without zone points.
// The game's data reaches this reader only through IZoneMapSource, so this file has no Unity or game types.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Zoning;

namespace CityAdvisor.src.Game
{
    /// <summary>One lot of the city: its corners, its land value, and why it is empty for a class (null: not empty).</summary>
    public sealed class ZoneLotInfo
    {
        public IReadOnlyList<ZonePoint> Polygon;
        public float Land;
    }

    /// <summary>One street of the city, eligible or not. The caller drops freeways, pedestrian streets, tunnels and streets under 48 m.</summary>
    public sealed class ZoneStreetInfo
    {
        public int Id;
        public IReadOnlyList<ZonePoint> CentreLine;   // from SplineToBezierPoints and GetPositionAlongBezierCurve
        public float HalfWidth;
        public float Flow;
        public float Y;

        /// <summary>The game has zone points on the left side (zoningPointsLeft). A side without them is never proposed.</summary>
        public bool ZonedLeft;

        /// <summary>The game has zone points on the right side (zoningPointsRight).</summary>
        public bool ZonedRight;
    }

    /// <summary>The game's data that the zone reader needs. Implemented by the game adapter (not written yet).</summary>
    public interface IZoneMapSource
    {
        int VegetationSweeps { get; }
        bool WarmingUp { get; }
        IReadOnlyList<ZoneLotInfo> Lots { get; }
        IReadOnlyList<ZoneStreetInfo> Streets { get; }
        IReadOnlyList<ZoneHome> Homes { get; }

        /// <summary>The land rule of a class (minLandValue and its bracket range). Unconfirmed names: see measures.</summary>
        ClassLand LandRule(TaxClass c);

        /// <summary>The cause of an empty lot for a class; null when the lot is not empty for it.</summary>
        ZoneCause? EmptyCause(int lot, TaxClass c);

        /// <summary>GetAreaDataBilinear and GetEnvironmentBilinear, in the scale of the mod (0 to 100).</summary>
        float LandAt(ZonePoint p);
        float AirAt(ZonePoint p);
        float QuietAt(ZonePoint p);
        float SecurityAt(ZonePoint p);
        float NatureAt(ZonePoint p);

        /// <summary>TerrainMaskMap.UnderWater.</summary>
        bool UnderWater(ZonePoint p);

        /// <summary>Parks._.InBorder: the point is inside a park.</summary>
        bool InPark(ZonePoint p);
    }

    /// <summary>
    /// Finds the places to zone for one class, in small steps: one step is at most 0.5 ms, checked after each unit of work.
    /// Stages: 1 lots (land and empty lots); 2 sides of each street (land, air, calm, security, nature, neighbours);
    /// 3 order of the sides (20); 4 free strip of each side in that order; 5 order of the free sides (5) and the answer.
    /// Never throws: a failure goes to <see cref="FirstError"/>.
    /// </summary>
    public sealed class ZoneMapReader
    {
        /// <summary>The longest work in one step.</summary>
        public const double StepMs = 0.5;

        /// <summary>The longest list that stage 3 keeps for the free check.</summary>
        public const int Candidates = 20;

        /// <summary>The distance from the centre line of the sides read in stage 2 (half a road + 13 m).</summary>
        public const float SideOffset = 13f;

        private readonly Stopwatch clock = new();
        private readonly Stopwatch unit = new();
        private IZoneMapSource source;
        private TaxClass target;
        private int stage;
        private int cursor;
        private bool started;

        private readonly List<float> lotLand = new();
        private readonly Dictionary<ZoneCause, int> causes = new();
        private int emptyLots;
        private ClassLand rule;
        private LandRanks ranks;

        private readonly List<(ZoneSide Side, ZoneNeighbours Near, ZoneStreetInfo Street)> fitting = new();
        private IReadOnlyList<ZonePlace> ordered = Array.Empty<ZonePlace>();
        private readonly List<(ZoneSide Side, ZoneNeighbours Near, ZoneStreetInfo Street)> free = new();
        private ZoneNeighbourhood neighbours;

        // B8: grid of the lots and of the streets (ids = list index), built in stages 1 and 2.
        private readonly ZoneIndex lotIndex = new();
        private readonly ZoneIndex roadIndex = new();
        private readonly List<int> hits = new();

        // B8: the stage 3 work, one side per unit.
        private readonly Dictionary<int, ZonePlace> bestByStreet = new();
        private int orderCursor;

        // B8: the candidate that stage 4 is checking, one cell per unit.
        private bool hasCandidate;
        private ZonePlace candidate;
        private int candidateStreet;
        private List<StripCell> candidateCells;
        private List<bool> candidateFree;
        private int candidateCell;

        public bool Running { get; private set; }

        /// <summary>The first error of this read. Null when there was none.</summary>
        public string FirstError { get; private set; }

        /// <summary>The answer when the read has ended. Null before that.</summary>
        public ZoneAnswer Answer { get; private set; }

        /// <summary>The stage now (1 to 5), for the log.</summary>
        public int Stage => stage;

        /// <summary>The longest single unit of work of this read, in ms, and its stage. For the log and the tests (B8).</summary>
        public double WorstUnitMs { get; private set; }

        public int WorstUnitStage { get; private set; }

        /// <summary>Checks made by the free stage so far (cells, lots and roads looked at). For the tests and the log.</summary>
        public long Checks { get; private set; }

        /// <summary>
        /// 2.7.0 CA-1: a read of this class has begun its work. A new scan must not start it again: in a big city the scans come faster than
        /// the read ends, and it would never end. The host reads again after it. A read that still waits for the game has no work to lose.
        /// </summary>
        public bool InWork(TaxClass c) => Running && started && target == c;

        /// <summary>Starts a read for a class. The answer before stays until this one ends.</summary>
        public void Start(IZoneMapSource from, TaxClass c)
        {
            Reset();
            Checks = 0;
            WorstUnitMs = 0;
            WorstUnitStage = 0;
            source = from;
            target = c;
            FirstError = null;
            Running = from != null;
            if (!Running)
            {
                FirstError = "ZoneMapReader: no source";
            }
        }

        /// <summary>Stops and forgets the answer: the row is closed, or the city closed.</summary>
        public void Cancel()
        {
            Reset();
            Answer = null;
        }

        /// <summary>One step of work. Returns true when the read ended in this call.</summary>
        public bool Step()
        {
            if (!Running)
            {
                return false;
            }
            if (source.WarmingUp || source.VegetationSweeps == 0)
            {
                return false;   // keeps Reading until the game has data
            }
            clock.Restart();
            while (Running && clock.Elapsed.TotalMilliseconds < StepMs)
            {
                try
                {
                    if (!started)
                    {
                        started = true;
                        rule = source.LandRule(target);
                    }
                    unit.Restart();
                    int unitStage = stage;
                    switch (stage)
                    {
                        case 1: StageLots(); break;
                        case 2: StageSides(); break;
                        case 3: StageOrder(); break;
                        case 4: StageFree(); break;
                        case 5: StageAnswer(); return true;
                    }
                    double unitMs = unit.Elapsed.TotalMilliseconds;
                    if (unitMs > WorstUnitMs)
                    {
                        WorstUnitMs = unitMs;
                        WorstUnitStage = unitStage;
                    }
                }
                catch (Exception e)
                {
                    FirstError ??= e.ToString();
                    Running = false;
                    Answer = new ZoneAnswer { Class = target, State = ZoneAnswerState.Failed };
                    return true;
                }
            }
            return !Running;
        }

        /// <summary>Stage 1: one lot per unit. Land values for the ranks; empty lots and their cause for the class.</summary>
        private void StageLots()
        {
            IReadOnlyList<ZoneLotInfo> lots = source.Lots;
            if (cursor < lots.Count)
            {
                ZoneLotInfo lot = lots[cursor];
                lotLand.Add(lot.Land);
                if (Bounds(lot.Polygon, 0, out double x0, out double z0, out double x1, out double z1))
                {
                    lotIndex.Add(cursor, x0, z0, x1, z1);
                }
                ZoneCause? cause = source.EmptyCause(cursor, target);
                if (cause.HasValue)
                {
                    emptyLots++;
                    causes[cause.Value] = causes.TryGetValue(cause.Value, out int n) ? n + 1 : 1;
                }
                cursor++;
                return;
            }
            ranks = LandRanks.Of(lotLand);
            neighbours = new ZoneNeighbourhood(source.Homes);
            Advance(2);
        }

        /// <summary>Stage 2: one street per unit. Both sides, three points each, at SideOffset from the line (3 m beyond the half road).
        /// A side without zone points is not read (B8).</summary>
        private void StageSides()
        {
            IReadOnlyList<ZoneStreetInfo> streets = source.Streets;
            if (cursor < streets.Count)
            {
                int index = cursor++;
                ZoneStreetInfo street = streets[index];
                if (street.CentreLine == null || street.CentreLine.Count < 2)
                {
                    return;
                }
                if (Bounds(street.CentreLine, (float)street.HalfWidth, out double x0, out double z0, out double x1, out double z1))
                {
                    roadIndex.Add(index, x0, z0, x1, z1);
                }
                foreach (bool left in new[] { true, false })
                {
                    if (!(left ? street.ZonedLeft : street.ZonedRight))
                    {
                        continue;
                    }
                    ZoneSide side = ReadSide(street, left);
                    if (!ZoneRank.LandFits(side, rule, ranks))
                    {
                        continue;
                    }
                    ZoneNeighbours near = neighbours.Of(side.At);
                    fitting.Add((side, near, street));
                }
                return;
            }
            cursor = 0;
            Advance(3);
        }

        /// <summary>
        /// Stage 3: one side per unit (B8; it was one step of the whole list, up to 1.3 ms). The best place of each street is kept,
        /// as ZoneRank.Order does; the last unit sorts the streets and keeps the best <see cref="Candidates"/>.
        /// </summary>
        private void StageOrder()
        {
            bool lower = ZoneRank.LowerIsBetter(target);
            if (orderCursor < fitting.Count)
            {
                var f = fitting[orderCursor++];
                if (f.Side == null)
                {
                    return;
                }
                ZonePlace place = ZoneRank.Place(target, f.Side, f.Near);
                if (!bestByStreet.TryGetValue(f.Side.StreetId, out ZonePlace old) || ZoneRank.Compare(place, old, lower) < 0)
                {
                    bestByStreet[f.Side.StreetId] = place;
                }
                return;
            }
            var list = bestByStreet.Values.ToList();
            list.Sort((a, b) => ZoneRank.Compare(a, b, lower));
            ordered = list.Take(Math.Max(0, Candidates)).ToList();
            Advance(4);
        }

        /// <summary>
        /// Stage 4: one cell per unit, for the candidates in the order of stage 3. A side is free when its strip has a free cell.
        /// B8: the work was one whole street per unit (up to 345 ms); now one cell per unit, and the lots and roads are
        /// found through the grid, not searched in full.
        /// </summary>
        private void StageFree()
        {
            if (!hasCandidate)
            {
                if (cursor >= ordered.Count)
                {
                    Advance(5);
                    return;
                }
                ZonePlace place = ordered[cursor++];
                int index = IndexOfStreet(place.Side.StreetId);
                if (index < 0)
                {
                    return;
                }
                ZoneStreetInfo street = source.Streets[index];
                candidate = place;
                candidateStreet = index;
                candidateCells = new List<StripCell>(FreeStrip.Cells(street.CentreLine, street.HalfWidth, place.Side.Left));
                candidateFree = new List<bool>(candidateCells.Count);
                candidateCell = 0;
                hasCandidate = true;
                return;
            }
            if (candidateCell < candidateCells.Count)
            {
                candidateFree.Add(CellIsFree(candidateCells[candidateCell++], candidateStreet));
                return;
            }
            FinishCandidate();
        }

        /// <summary>The last unit of a candidate: the longest free run, its middle, and the land check there.</summary>
        private void FinishCandidate()
        {
            hasCandidate = false;
            (int from, int count) = FreeStrip.LongestRun(candidateFree);
            if (count < 1)
            {
                return;
            }
            // The side moves to the middle of the free run; its land must still fit there.
            ZonePoint centre = FreeStrip.RunCentre(candidateCells, from, count);
            candidate.Side.At = centre;
            float land = source.LandAt(centre);
            var landCheck = new ZoneSide { Land = new[] { land, land, land } };
            if (!ZoneRank.LandFits(landCheck, rule, ranks))
            {
                return;
            }
            ZoneStreetInfo street = source.Streets[candidateStreet];
            free.Add((candidate.Side, neighbours.Of(centre), street));
        }

        /// <summary>Stage 5: the final order and the answer.</summary>
        private void StageAnswer()
        {
            IReadOnlyList<ZonePlace> places = ZoneRank.Order(target, free.Select(f => (f.Side, f.Near)).ToList(), ZoneAnswer.MaxPlaces);
            ZoneCause cause = causes.Count == 0 ? ZoneCause.None : causes.OrderByDescending(kv => kv.Value).First().Key;
            Answer = ZoneAnswer.Of(target, emptyLots, cause, fitting.Count, places, freeChecked: true);
            Running = false;
        }

        private ZoneSide ReadSide(ZoneStreetInfo street, bool left)
        {
            IReadOnlyList<ZonePoint> line = street.CentreLine;
            // The middle of the side: the mid point of the line, pushed sideways by SideOffset + half road.
            ZonePoint mid = line[line.Count / 2];
            ZonePoint prev = line[Math.Max(0, line.Count / 2 - 1)], next = line[Math.Min(line.Count - 1, line.Count / 2 + 1)];
            double dx = next.X - prev.X, dz = next.Z - prev.Z;
            double len = Math.Sqrt(dx * dx + dz * dz);
            double nx = len > 0 ? -dz / len : 0, nz = len > 0 ? dx / len : 1;
            double sign = left ? 1 : -1;
            double offset = street.HalfWidth + SideOffset;

            // B8: plain loops, no LINQ: one street is one unit of stage 2 and must stay small.
            var points = new ZonePoint[3];
            points[0] = new ZonePoint(line[0].X + sign * nx * offset, line[0].Z + sign * nz * offset);
            points[1] = new ZonePoint(mid.X + sign * nx * offset, mid.Z + sign * nz * offset);
            points[2] = new ZonePoint(line[line.Count - 1].X + sign * nx * offset, line[line.Count - 1].Z + sign * nz * offset);
            var land = new float[3];
            for (int k = 0; k < 3; k++)
            {
                land[k] = source.LandAt(points[k]);
            }
            var side = new ZoneSide
            {
                StreetId = street.Id,
                Left = left,
                At = points[1],
                Y = street.Y,
                Land = land,
                Air = Mean(points, source.AirAt),
                Quiet = Mean(points, source.QuietAt),
                Security = Mean(points, source.SecurityAt),
                Nature = Mean(points, source.NatureAt),
                Flow = street.Flow,
            };
            return side;
        }

        private static float? Mean(ZonePoint[] points, Func<ZonePoint, float> at)
        {
            float sum = 0f;
            for (int k = 0; k < points.Length; k++)
            {
                sum += at(points[k]);
            }
            return sum / points.Length;
        }

        /// <summary>A cell is free when no lot, no other road and no water or park touches it. Lots and roads come from the grid.</summary>
        private bool CellIsFree(StripCell cell, int streetIndex)
        {
            Checks++;
            if (source.UnderWater(cell.Centre) || source.InPark(cell.Centre))
            {
                return false;
            }
            Bounds(new[] { cell.A, cell.B, cell.C, cell.D }, 0, out double x0, out double z0, out double x1, out double z1);
            lotIndex.Query(x0, z0, x1, z1, hits);
            IReadOnlyList<ZoneLotInfo> lots = source.Lots;
            foreach (int i in hits)
            {
                Checks++;
                if (FreeStrip.TouchesLot(cell, lots[i].Polygon))
                {
                    return false;
                }
            }
            roadIndex.Query(x0, z0, x1, z1, hits);
            IReadOnlyList<ZoneStreetInfo> streets = source.Streets;
            foreach (int i in hits)
            {
                if (i == streetIndex)
                {
                    continue;
                }
                Checks++;
                ZoneStreetInfo other = streets[i];
                if (FreeStrip.TouchesRoad(cell, other.CentreLine, other.HalfWidth))
                {
                    return false;
                }
            }
            return true;
        }

        private int IndexOfStreet(int id)
        {
            IReadOnlyList<ZoneStreetInfo> streets = source.Streets;
            for (int i = 0; i < streets.Count; i++)
            {
                if (streets[i].Id == id)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>The box of points, padded. False when there are fewer than 3 points (lots) or 2 (lines).</summary>
        private static bool Bounds(IReadOnlyList<ZonePoint> points, float pad, out double minX, out double minZ, out double maxX, out double maxZ)
        {
            minX = minZ = double.MaxValue;
            maxX = maxZ = double.MinValue;
            if (points == null || points.Count < 2)
            {
                return false;
            }
            foreach (ZonePoint p in points)
            {
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minZ = Math.Min(minZ, p.Z);
                maxZ = Math.Max(maxZ, p.Z);
            }
            minX -= pad + 0.5;
            minZ -= pad + 0.5;
            maxX += pad + 0.5;
            maxZ += pad + 0.5;
            return true;
        }

        private void Advance(int next)
        {
            stage = next;
            cursor = 0;
        }

        private void Reset()
        {
            stage = 1;
            cursor = 0;
            started = false;
            Running = false;
            lotLand.Clear();
            causes.Clear();
            emptyLots = 0;
            fitting.Clear();
            free.Clear();
            ordered = Array.Empty<ZonePlace>();
            ranks = null;
            neighbours = null;
            lotIndex.Clear();
            roadIndex.Clear();
            bestByStreet.Clear();
            orderCursor = 0;
            hasCandidate = false;
            candidate = null;
            candidateCells = null;
            candidateFree = null;
            candidateCell = 0;
        }
    }
}
